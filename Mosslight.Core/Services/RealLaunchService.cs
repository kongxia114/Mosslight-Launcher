using System.Diagnostics;
using System.Text.Json.Nodes;
using System.Text;
using Mosslight.Core.Localization;
using Mosslight.Core.Services.Engine;
using Mosslight.Core.Services.Auth;
using Mosslight.Core.Settings;

namespace Mosslight.Core.Services;

// 启动游戏的真实现：拼版本 / 合并 JSON → LaunchPlanBuilder → 解 natives → 起进程收日志。

/// <summary>真实的启动服务。</summary>
public sealed class RealLaunchService : ILaunchService
{
    /// <summary>
    /// 会走 profile 安装、并且能从父版本补一份 `.jar` 的加载器；⚠️ 只有这三家：它们的客户端 jar
    /// 就是原版那几个字节（Knot 在运行时改字节码）。
    /// </summary>
    private static readonly string[] ProfileLoaderKeys = { "fabric", "quilt", "legacy_fabric" };

    private readonly AppSettings _settings;
    private readonly RealGameService _games;
    private readonly RealJavaService _java;
    private readonly VersionSettings _versionSettings;
    private readonly IAccountService _accounts;

    private Process? _process;
    private readonly object _lock = new();

    public RealLaunchService(
        AppSettings settings,
        RealGameService games,
        RealJavaService java,
        VersionSettings versionSettings,
        IAccountService? accounts = null)
    {
        _settings = settings;
        _games = games;
        _java = java;
        _versionSettings = versionSettings;
        _accounts = accounts ?? new RealAccountService(AppSettings.ResolveConfigDir(AppContext.BaseDirectory));
    }

    public bool IsPrototype => false;

    public bool IsRunning
    {
        get
        {
            lock (_lock)
            {
                return _process is { HasExited: false };
            }
        }
    }

    /// <summary>游戏退出（参数：退出码）。</summary>
    public event EventHandler<int>? GameExited;

    /// <summary>游戏进程输出的一行（stdout + stderr 合流）。</summary>
    public event EventHandler<string>? GameOutput;

    private EffectiveSettings LauncherDefaults() => new(
        JavaPath: _settings.GetString("java_path") ?? string.Empty,
        MinMemory: _settings.MinMemory,
        MaxMemory: _settings.MaxMemory,
        // 启动器没有"全局 JVM 参数"这一项，所以默认就是空
        ExtraJvmArgs: string.Empty,
        ExtraGameArgs: _settings.GetString("game_args") ?? string.Empty,
        CustomInfo: string.Empty,
        ServerAddress: string.Empty,
        Icon: string.Empty);

    /// <summary>
    /// 把这次启动最终会用的参数算出来（合上「版本设置」覆盖），但不起进程；⚠️ 合的是「版本覆盖
    /// &gt; 启动器默认」两层。
    /// </summary>
    public LaunchRequest ResolveRequest(LaunchRequest request)
    {
        var versionId = string.IsNullOrEmpty(request.Version.Id)
            ? request.Version.DirName
            : request.Version.Id;

        var effective = _versionSettings.Resolve(versionId, LauncherDefaults());

        // 请求里**显式给了**的项优先（那是界面当下就想要的值），
        // 没给的才落到"版本覆盖 → 启动器默认"这条链上
        return request with
        {
            MaxMemoryMb = request.MaxMemoryMb > 0 ? request.MaxMemoryMb : effective.MaxMemory,
            MinMemoryMb = request.MinMemoryMb > 0
                ? Math.Min(request.MinMemoryMb, effective.MaxMemory)
                : effective.MinMemory,
            ExtraJvmArgs = !string.IsNullOrEmpty(request.ExtraJvmArgs)
                ? request.ExtraJvmArgs
                : effective.ExtraJvmArgs,
            ExtraGameArgs = !string.IsNullOrEmpty(request.ExtraGameArgs)
                ? request.ExtraGameArgs
                : effective.ExtraGameArgs,
            CustomInfo = !string.IsNullOrEmpty(request.CustomInfo)
                ? request.CustomInfo
                : effective.CustomInfo,
            ServerAddress = !string.IsNullOrEmpty(request.ServerAddress)
                ? request.ServerAddress
                : effective.ServerAddress,
            // 版本设置里指定了 Java 就用它（这条**排在 request.Java 前面**，
            // 见 ResolveJavaPath 的优先级说明）
            JavaPath = !string.IsNullOrEmpty(request.JavaPath)
                ? request.JavaPath
                : effective.JavaPath,
        };
    }

    public async Task<LaunchResult> LaunchAsync(
        LaunchRequest request,
        IProgress<LaunchProgress>? progress = null,
        CancellationToken token = default)
    {
        var warnings = new List<string>();
        var missing = new List<string>();

        try
        {
            // 第三方账户的依赖 / 续期都是网络 + 文件操作，必须在这个 async 方法里等，
            // 不能塞进下面那个同步的 Launch()（里面没有 await 的位置）。
            var prepared = await PrepareThirdPartyAsync(request, warnings, progress, token).ConfigureAwait(false);
            if (prepared.Error is not null)
            {
                progress?.Report(new LaunchProgress(LaunchStage.Failed, prepared.Error, 0));
                return new LaunchResult(false, prepared.Error, Warnings: warnings, MissingLibraries: missing);
            }
            request = prepared.Request;

            return await Task.Run(
                () => Launch(request, progress, warnings, missing, token),
                token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            progress?.Report(new LaunchProgress(LaunchStage.Failed, Localizer.Tr("已取消"), 0));
            return new LaunchResult(false, Localizer.Tr("已取消"));
        }
        catch (Exception ex)
        {
            var message = Localizer.Tr("启动失败：{err}", ("err", ex.Message));
            progress?.Report(new LaunchProgress(LaunchStage.Failed, message, 0));
            return new LaunchResult(false, message, Warnings: warnings, MissingLibraries: missing);
        }
    }

    /// <summary>
    /// 第三方账户启动前要做的事：1. 检查 `Libraries/authlib-injector.jar`（缺了直接拦，别让玩家进
    /// 一个没皮肤的游戏）2. token 快过期就续，续完写回 accounts.json。
    /// </summary>
    private async Task<(LaunchRequest Request, string? Error)> PrepareThirdPartyAsync(
        LaunchRequest request, List<string> warnings, IProgress<LaunchProgress>? progress,
        CancellationToken token)
    {
        if (request.Account is not { Kind: AccountKind.ThirdParty } third
            || third.AuthServer.Length == 0)
        {
            return (request, null);
        }

        // 依赖不在就**先下**，不要一上来就拦：用户不需要手动去拷文件
        if (!AuthlibInjectorInstaller.IsReady)
        {
            progress?.Report(new LaunchProgress(LaunchStage.CheckingFiles,
                Localizer.Tr("正在准备第三方验证依赖（authlib-injector）…"), 0.1, true));
            var download = await AuthlibInjectorInstaller.EnsureAsync(
                new Progress<string>(text =>
                    progress?.Report(new LaunchProgress(LaunchStage.CheckingFiles, text, 0.11, true))),
                token).ConfigureAwait(false);
            if (!download.Ok || !AuthlibInjectorInstaller.IsReady)
            {
                var failed = Localizer.Tr("下载失败，请检查网络，或手动下载放入 Libraries 文件夹");
                return (request, failed + Environment.NewLine + AuthlibInjectorInstaller.TargetPath);
            }
            progress?.Report(new LaunchProgress(LaunchStage.CheckingFiles,
                Localizer.Tr("authlib-injector 已就绪"), 0.12));
        }

        if (!ThirdPartyTokens.NeedsRefresh(third))
        {
            return (request, null);
        }

        var refreshed = await ThirdPartyTokens.EnsureFreshAsync(third, token).ConfigureAwait(false);
        if (refreshed.Error is not null)
        {
            // 续期失败不拦启动：token 可能还能用几小时，先让玩家进游戏
            warnings.Add(Localizer.Tr("登录凭据刷新失败：{err}（本次仍尝试启动）", ("err", refreshed.Error)));
            return (request, null);
        }

        if (_accounts is RealAccountService real)
        {
            real.UpdateThirdPartyTokens(refreshed.Account.Name, refreshed.Account.AccessToken,
                refreshed.Account.RefreshToken, refreshed.Account.ClientToken,
                refreshed.Account.TokenExpiresAt);
        }
        return (request with { Account = refreshed.Account, AccessToken = refreshed.Account.AccessToken }, null);
    }

    private LaunchResult Launch(
        LaunchRequest request,
        IProgress<LaunchProgress>? progress,
        List<string> warnings,
        List<string> missing,
        CancellationToken token)
    {
        void Report(LaunchStage stage, string message, double fraction = 0, bool indeterminate = false)
            => progress?.Report(new LaunchProgress(stage, message, fraction, indeterminate));

        // 0. 合上「版本设置」那一层覆盖
        // ⚠️ 必须在最前面：内存、JVM 参数、自动进服、自定义信息都可能被
        // `versions.json` 里针对这个版本的设置改掉，拼命令行之前就得定下来。
        request = ResolveRequest(request);

        // 1. 解析版本
        Report(LaunchStage.Preparing, Localizer.Tr("正在准备 {name}…", ("name", request.Version.Name)), 0.05);

        var mcDir = string.IsNullOrWhiteSpace(request.MinecraftDir)
            ? _games.ResolveMinecraftDir()
            : request.MinecraftDir;

        var versionDir = !string.IsNullOrEmpty(request.VersionDir)
            ? request.VersionDir!
            : (!string.IsNullOrEmpty(request.Version.Path)
                ? request.Version.Path
                : VersionJsonLoader.VersionDir(mcDir, request.Version.Id));

        token.ThrowIfCancellationRequested();

        var vj = VersionJsonLoader.Load(mcDir, request.Version.Id);

        // 版本设置里可以强制开 / 关隔离；没设就跟随扫描器的自动判断。
        var perVersion = _versionSettings.Get(request.Version.Id);
        var isolated = perVersion.Isolated ?? request.Version.Isolated;
        var gameDir = isolated ? versionDir : mcDir;

        // 首次启动写游戏语言：只在没有 options.txt 时写一次，已有就绝不覆盖。
        var gameLocale = GameLocales.Resolve(_settings.GameLanguage, Localizer.CurrentLanguage);
        if (GameLocales.SeedOptions(gameDir, gameLocale))
        {
            Report(LaunchStage.Preparing,
                Localizer.Tr("首次启动：把游戏语言设成 {lang}",
                    ("lang", GameLocales.NativeName(gameLocale))), 0.12);
        }

        // 2. 挑 Java
        var javaPath = ResolveJavaPath(request, vj);
        if (javaPath is null)
        {
            var need = JavaScanner.RequiredMajor(vj);
            var message = Localizer.Tr("没找到 Java {n}，请先安装", ("n", need));
            Report(LaunchStage.Failed, message, 0);
            return new LaunchResult(false, message, Warnings: warnings, MissingLibraries: missing);
        }

        // 3. 拼启动计划
        Report(LaunchStage.CheckingFiles, Localizer.Tr("正在检查文件…"), 0.2);

        // ⚠️ 只给 Fabric / Quilt / Legacy Fabric 补实例 jar；Forge / NeoForge 安装器已补，Cleanroom / OptiFine 的补丁 jar 不能被覆盖。
        if (request.Version.LoaderKey is { Length: > 0 } loaderKey
            && Array.Exists(ProfileLoaderKeys, k => string.Equals(k, loaderKey, StringComparison.OrdinalIgnoreCase))
            && LoaderInstaller.EnsureInstanceJar(mcDir, request.Version.Id))
        {
            Report(LaunchStage.CheckingFiles,
                Localizer.Tr("把原版客户端 jar 复制成实例自己的（{id}.jar）",
                    ("id", request.Version.Id)), 0.22);
        }

        var assetsFixed = RepairAssetsAsync(
            vj, mcDir, token,
            (done, total) => Report(LaunchStage.CheckingFiles,
                Localizer.Tr("正在补齐资源文件 {done}/{total}…", ("done", done), ("total", total)),
                0.18, true)).GetAwaiter().GetResult();
        if (assetsFixed > 0)
        {
            Report(LaunchStage.CheckingFiles,
                Localizer.Tr("补齐了 {n} 个资源文件…", ("n", assetsFixed)), 0.18);
        }

        var plan = BuildPlan(request, mcDir, versionDir, gameDir, vj, javaPath, isolated);
        warnings.AddRange(plan.Warnings);
        missing.AddRange(plan.MissingLibraries);

        if (plan.MissingLibraries.Count > 0)
        {
            Report(LaunchStage.CheckingFiles,
                Localizer.Tr("有 {n} 个库不在本地，正在补下…", ("n", plan.MissingLibraries.Count)), 0.25);
            var repaired = RepairLibrariesAsync(vj.Libraries, mcDir, plan.MissingLibraries, token).GetAwaiter().GetResult();
            if (repaired > 0)
            {
                plan = BuildPlan(request, mcDir, versionDir, gameDir, vj, javaPath, isolated);
                missing.Clear();
                missing.AddRange(plan.MissingLibraries);
            }
        }

        if (plan.MissingLibraries.Count > 0)
        {
            var names = string.Join("、", plan.MissingLibraries.Take(5));
            var message = Localizer.Tr(
                "缺少 {n} 个库文件，启动会失败（{names}…）。请重装这个版本或对应的加载器。",
                ("n", plan.MissingLibraries.Count), ("names", names));
            Report(LaunchStage.Failed, message, 0);
            return new LaunchResult(false, message, Warnings: warnings, MissingLibraries: missing);
        }

        token.ThrowIfCancellationRequested();

        // 4. 解压 natives
        if (plan.NeedsNatives)
        {
            Report(LaunchStage.ExtractingNatives, Localizer.Tr("正在解压原生库…"), 0.35);
            var result = NativesExtractor.EnsureNatives(
                vj, mcDir, versionDir, request.Version.Id,
                log: text => warnings.Add(text));

            if (result.Missing.Count > 0)
            {
                warnings.Add(Localizer.Tr("有 {n} 个原生库没解出来", ("n", result.Missing.Count)));
            }
        }

        token.ThrowIfCancellationRequested();

        // 5. 起进程
        Report(LaunchStage.Launching, Localizer.Tr("正在启动游戏…"), 0.8);

        var commandLine = plan.Describe();
        var processId = StartProcess(plan, mcDir, warnings, perVersion.WindowTitle);

        if (processId is null)
        {
            var message = Localizer.Tr("游戏进程没能起来 —— 检查一下 Java 路径：{path}", ("path", javaPath));
            Report(LaunchStage.Failed, message, 0);
            return new LaunchResult(false, message, CommandLine: commandLine,
                Warnings: warnings, MissingLibraries: missing);
        }

        Report(LaunchStage.Running, Localizer.Tr("游戏已启动"), 1.0);
        return new LaunchResult(
            Ok: true,
            Message: Localizer.Tr("游戏已启动（进程 {pid}）", ("pid", processId.Value)),
            ProcessId: processId,
            CommandLine: commandLine,
            MissingLibraries: missing,
            Warnings: warnings);
    }

    /// <summary>这次用哪个 java.exe。</summary>
    private string? ResolveJavaPath(LaunchRequest request, VersionJson vj)
    {
        if (!string.IsNullOrWhiteSpace(request.JavaPath) && File.Exists(request.JavaPath))
        {
            return request.JavaPath;
        }

        if (request.Java is not null && request.Java.Usable && File.Exists(request.Java.Path))
        {
            return request.Java.Path;
        }

        // ⚠️ 界面异步扫 Java，用户可能先点启动；Detected 为空时在这里补一次同步扫描，避免误报“没找到 Java”。
        if (!_java.HasScanned)
        {
            try
            {
                _java.ScanAsync().GetAwaiter().GetResult();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
                                          or OperationCanceledException)
            {
                // 扫不动就按"没找到"往下走，下面会给出说明
            }
        }

        var required = JavaScanner.RequiredMajor(vj);
        var (picked, _) = JavaScanner.PickJava(
            _java.Detected.Select(r => new JavaProbe(
                r.Path, r.Version, r.Major, r.Vendor, r.Architecture, r.Error)),
            required,
            _settings.GetString("java_path") ?? string.Empty);

        return picked?.Path;
    }

    private static readonly HttpClient LibraryHttp = new() { Timeout = TimeSpan.FromSeconds(60) };

    private static async Task<int> RepairLibrariesAsync(
        JsonArray libraries, string mcDir, IReadOnlyList<string> missing, CancellationToken token)
    {
        var wanted = missing.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var repaired = 0;

        foreach (var node in libraries)
        {
            if (node is not JsonObject lib)
            {
                continue;
            }

            var name = lib["name"] is JsonValue nameNode ? nameNode.GetValue<string>() : string.Empty;
            if (name.Length == 0 || !wanted.Contains(name))
            {
                continue;
            }

            string? relative = null;
            string? url = null;
            if (lib["downloads"] is JsonObject downloads && downloads["artifact"] is JsonObject artifact)
            {
                relative = artifact["path"] is JsonValue p ? p.GetValue<string>() : null;
                url = artifact["url"] is JsonValue u ? u.GetValue<string>() : null;
            }

            if (string.IsNullOrEmpty(relative))
            {
                var (mavenPath, _) = LaunchRules.MavenToPath(name);
                relative = mavenPath;
            }

            if (string.IsNullOrEmpty(url) && !string.IsNullOrEmpty(relative)
                && lib["url"] is JsonValue baseNode)
            {
                url = baseNode.GetValue<string>().TrimEnd('/') + "/" + relative;
            }

            if (string.IsNullOrEmpty(relative) || string.IsNullOrEmpty(url))
            {
                continue;
            }

            var target = Path.Combine(
                mcDir, "libraries", relative.Replace('/', Path.DirectorySeparatorChar));
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                if (File.Exists(target))
                {
                    repaired++;
                    continue;
                }

                var bytes = await LibraryHttp.GetByteArrayAsync(url, token).ConfigureAwait(false);
                await File.WriteAllBytesAsync(target, bytes, token).ConfigureAwait(false);
                repaired++;
            }
            catch (Exception)
            {
            }
        }

        return repaired;
    }
    private static readonly HttpClient AssetHttp = new() { Timeout = TimeSpan.FromSeconds(60) };

    private static async Task<int> RepairAssetsAsync(
        VersionJson vj, string mcDir, CancellationToken token, Action<int, int>? progress = null)
    {
        var assetsDir = Path.Combine(mcDir, "assets");
        var indexId = string.IsNullOrEmpty(vj.AssetIndexId) ? vj.Assets : vj.AssetIndexId;
        if (string.IsNullOrEmpty(indexId))
        {
            return 0;
        }

        var indexPath = Path.Combine(assetsDir, "indexes", indexId + ".json");
        if (!File.Exists(indexPath))
        {
            var indexUrl = vj.AssetIndexNode?["url"] is JsonValue urlNode
                ? urlNode.GetValue<string>()
                : null;
            if (string.IsNullOrEmpty(indexUrl))
            {
                return 0;
            }

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(indexPath)!);
                var bytes = await AssetHttp.GetByteArrayAsync(indexUrl, token).ConfigureAwait(false);
                await File.WriteAllBytesAsync(indexPath, bytes, token).ConfigureAwait(false);
            }
            catch (Exception)
            {
                return 0;
            }
        }

        JsonObject? index;
        try
        {
            index = JsonNode.Parse(await File.ReadAllTextAsync(indexPath, token).ConfigureAwait(false)) as JsonObject;
        }
        catch (Exception)
        {
            return 0;
        }

        if (index?["objects"] is not JsonObject objects)
        {
            return 0;
        }

        var missing = new List<string>();
        foreach (var (_, node) in objects)
        {
            var hash = node?["hash"] is JsonValue h ? h.GetValue<string>() : null;
            if (string.IsNullOrEmpty(hash) || hash.Length < 4)
            {
                continue;
            }

            var target = Path.Combine(assetsDir, "objects", hash[..2], hash);
            if (!File.Exists(target))
            {
                missing.Add(hash);
            }
        }

        if (missing.Count == 0)
        {
            return 0;
        }

        var total = missing.Distinct(StringComparer.Ordinal).Count();
        var completed = 0;
        using var gate = new SemaphoreSlim(8);
        var tasks = missing.Distinct(StringComparer.Ordinal).Select(async hash =>
        {
            await gate.WaitAsync(token).ConfigureAwait(false);
            try
            {
                var target = Path.Combine(assetsDir, "objects", hash[..2], hash);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                foreach (var baseUrl in new[]
                         {
                             "https://resources.download.minecraft.net",
                             "https://bmclapi2.bangbang93.com/assets",
                         })
                {
                    try
                    {
                        var bytes = await AssetHttp
                            .GetByteArrayAsync($"{baseUrl}/{hash[..2]}/{hash}", token)
                            .ConfigureAwait(false);
                        await File.WriteAllBytesAsync(target, bytes, token).ConfigureAwait(false);
                        progress?.Invoke(Interlocked.Increment(ref completed), total);
                        return 1;
                    }
                    catch (Exception)
                    {
                    }
                }

                return 0;
            }
            finally
            {
                gate.Release();
            }
        }).ToList();

        var done = 0;
        foreach (var value in await Task.WhenAll(tasks).ConfigureAwait(false))
        {
            done += value;
        }

        return done;
    }

    private static LaunchPlan BuildPlan(LaunchRequest request, string mcDir, string versionDir,
        string gameDir, VersionJson vj, string javaPath, bool isolated)
    {
        var planRequest = new LaunchPlanRequest
        {
            MinecraftDir = mcDir,
            VersionId = request.Version.Id,
            VersionDir = versionDir,
            JavaPath = javaPath,
            Username = request.Account?.Name ?? "Player",
            Uuid = request.Account?.Uuid ?? string.Empty,
            AccessToken = request.Account?.Kind == AccountKind.Offline
                ? "0"
                : request.Account?.AccessToken.Length > 0 ? request.Account!.AccessToken : request.AccessToken,
            UserType = request.Account?.Kind switch
            {
                AccountKind.Microsoft => "msa",
                AccountKind.ThirdParty => "mojang",
                _ => "legacy",
            },
            MinMemoryMb = request.MinMemoryMb,
            MaxMemoryMb = request.MaxMemoryMb,
            Width = request.Width,
            Height = request.Height,
            ExtraJvmArgs = request.ExtraJvmArgs,
            ExtraGameArgs = request.ExtraGameArgs,
            ServerAddress = request.ServerAddress,
            VersionType = request.CustomInfo,
            LoaderLabel = request.Version.Loader == "Vanilla" ? string.Empty : request.Version.Loader,
            Isolated = isolated,
            GameDir = gameDir,
            AuthServer = request.Account?.AuthServer ?? string.Empty,
            Locale = Localizer.CurrentLanguage,
            LauncherName = AppInfo.AppName,
            LauncherVersion = AppInfo.AppVersion,
            Version = vj,
        };

        return LaunchPlanBuilder.Build(planRequest);
    }

    public LaunchPlan? TryBuildPlan(LaunchRequest request, out string? error)
    {
        request = ResolveRequest(request);

        var mcDir = string.IsNullOrWhiteSpace(request.MinecraftDir)
            ? _games.ResolveMinecraftDir()
            : request.MinecraftDir;
        var versionDir = !string.IsNullOrEmpty(request.VersionDir)
            ? request.VersionDir!
            : (!string.IsNullOrEmpty(request.Version.Path)
                ? request.Version.Path
                : VersionJsonLoader.VersionDir(mcDir, request.Version.Id));

        var vj = VersionJsonLoader.Load(mcDir, request.Version.Id);
        var perVersion = _versionSettings.Get(request.Version.Id);
        var isolated = perVersion.Isolated ?? request.Version.Isolated;
        var gameDir = isolated ? versionDir : mcDir;

        var javaPath = ResolveJavaPath(request, vj);
        if (javaPath is null)
        {
            var need = JavaScanner.RequiredMajor(vj);
            error = Localizer.Tr("没找到 Java {n}，请先安装", ("n", need));
            return null;
        }

        error = null;
        return BuildPlan(request, mcDir, versionDir, gameDir, vj, javaPath, isolated);
    }
    private int? StartProcess(LaunchPlan plan, string mcDir, List<string> warnings,
        string? windowTitle)
    {
        // 工作目录**必须是版本目录**：游戏用它当 `--gameDir` 的相对基准，
        // 而且版本隔离的存档就写在里面。用 exe 目录的话存档会跑到启动器那边去。
        var workingDirectory = plan.WorkingDirectory;
        if (!Directory.Exists(workingDirectory))
        {
            workingDirectory = mcDir;
        }

        var psi = new ProcessStartInfo
        {
            FileName = plan.Java,
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };

        // Args[0] 是 java.exe 自己，从 1 开始才是参数
        for (var i = 1; i < plan.Args.Count; i++)
        {
            psi.ArgumentList.Add(plan.Args[i]);
        }

        var process = new Process { StartInfo = psi, EnableRaisingEvents = true };

        process.OutputDataReceived += (_, e) =>
        {
            if (e.Data is not null)
            {
                GameOutput?.Invoke(this, e.Data);
            }
        };
        process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is not null)
            {
                GameOutput?.Invoke(this, e.Data);
            }
        };
        process.Exited += (_, _) =>
        {
            int code;
            try
            {
                code = process.ExitCode;
            }
            catch (InvalidOperationException)
            {
                code = -1;
            }
            GameExited?.Invoke(this, code);

            lock (_lock)
            {
                if (ReferenceEquals(_process, process))
                {
                    _process = null;
                }
            }
            process.Dispose();
        };

        try
        {
            if (!process.Start())
            {
                warnings.Add(Localizer.Tr("Process.Start 返回了 false"));
                process.Dispose();
                return null;
            }
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            lock (_lock)
            {
                _process = process;
            }
            return process.Id;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException
                                      or PlatformNotSupportedException or IOException)
        {
            warnings.Add(Localizer.Tr("起进程失败：{err}", ("err", ex.Message)));
            process.Dispose();
            return null;
        }
    }

    private const int WmSetText = 0x000C;

    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern bool SetWindowTextW(IntPtr hWnd, string text);

    private static void ApplyWindowTitle(Process process, string? title)
    {
        if (string.IsNullOrWhiteSpace(title) || !OperatingSystem.IsWindows())
        {
            return;
        }

        _ = Task.Run(async () =>
        {
            for (var i = 0; i < 120; i++)
            {
                await Task.Delay(500).ConfigureAwait(false);
                try
                {
                    process.Refresh();
                    if (process.HasExited)
                    {
                        return;
                    }
                    var handle = process.MainWindowHandle;
                    if (handle == IntPtr.Zero)
                    {
                        continue;
                    }
                    SetWindowTextW(handle, title);
                }
                catch (Exception ex) when (ex is InvalidOperationException
                                              or System.ComponentModel.Win32Exception or NotSupportedException)
                {
                    return;
                }
            }
        });
    }
    /// <summary>把还在跑的游戏进程停掉：先请求它自己关窗口，超时才强杀。</summary>
    public void Stop()
    {
        Process? process;
        lock (_lock)
        {
            process = _process;
        }
        if (process is null)
        {
            return;
        }

        int pid;
        try
        {
            if (process.HasExited)
            {
                return;
            }
            pid = process.Id;
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception
                                      or NotSupportedException)
        {
            return;
        }

        if (!TryRequestClose(process))
        {
            KillTree(pid);
            return;
        }

        _ = Task.Run(async () =>
        {
            for (var i = 0; i < 40; i++)
            {
                await Task.Delay(200).ConfigureAwait(false);
                if (!IsAlive(pid))
                {
                    return;
                }
            }
            KillTree(pid);
        });
    }

    private const int WmClose = 0x0010;

    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Auto,
        SetLastError = true)]
    private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    private static bool TryRequestClose(Process process)
    {
        if (!OperatingSystem.IsWindows())
        {
            return false;
        }
        try
        {
            process.Refresh();
            var handle = process.MainWindowHandle;
            return handle != IntPtr.Zero && PostMessage(handle, WmClose, IntPtr.Zero, IntPtr.Zero);
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception
                                      or NotSupportedException)
        {
            return false;
        }
    }

    private static bool IsAlive(int pid)
    {
        try
        {
            using var process = Process.GetProcessById(pid);
            return !process.HasExited;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return false;
        }
    }

    private static void KillTree(int pid)
    {
        try
        {
            using var process = Process.GetProcessById(pid);
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException
                                      or System.ComponentModel.Win32Exception or NotSupportedException)
        {
        }
    }
}
