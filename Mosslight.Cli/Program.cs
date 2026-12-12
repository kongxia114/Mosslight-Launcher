using System.Diagnostics;
using Mosslight.Core.Services;
using Mosslight.Core.Services.Engine;
using Mosslight.Core.Settings;

namespace Mosslight.Cli;

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;

        if (args.Length == 0 || IsHelp(args[0]))
        {
            PrintHelp();
            return 0;
        }

        var command = args[0].ToLowerInvariant();
        var rest = args.Skip(1).ToArray();
        var options = Options.Parse(rest);
        var positional = options.Positional.ToArray();

        try
        {
            return command switch
            {
                "list" or "ls" or "versions" => await ListAsync(options),
                "java" => await JavaAsync(options),
                "launch" or "run" => await LaunchAsync(positional, options),
                "script" or "export-script" => await ScriptAsync(positional, options),
                _ => Unknown(command),
            };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
                                      or InvalidOperationException or ArgumentException)
        {
            Console.Error.WriteLine($"失败：{ex.Message}");
            return 1;
        }
    }

    private static bool IsHelp(string text)
        => text is "-h" or "--help" or "help" or "/?";

    private static int Unknown(string command)
    {
        Console.Error.WriteLine($"不认识的命令：{command}");
        PrintHelp();
        return 1;
    }

    private static void PrintHelp()
    {
        Console.WriteLine("""
            mosslight —— Mosslight Launcher 的命令行入口（Linux / Windows 通用）

            用法：
              mosslight list   [--dir <游戏目录>]            列出本地已安装版本
              mosslight java   [--dir <游戏目录>]            列出扫描到的 Java
              mosslight launch <版本 id|名称> [--user <名字>] [--dir <游戏目录>] [--wait]
                                                            启动一个版本
              mosslight script <版本 id|名称> [--user <名字>] [--dir <游戏目录>] [--out <文件>]
                                                            导出启动脚本（Linux 出 .sh，Windows 出 .bat）

            选项：
              --dir <路径>     指定游戏目录（等价于设置里的「游戏目录」，会写进配置）
              --user <名字>    离线用户名，默认 Player
              --wait           等游戏进程退出再返回（退出码跟游戏一致）
              --out <文件>     脚本输出路径，默认 ./mosslight-<版本>.sh|bat

            配置目录：<程序目录>/Mosslight（写不了就退到 ~/.config/Mosslight 或 %APPDATA%\Mosslight）
            """);
    }

    private static async Task<int> ListAsync(Options options)
    {
        var (settings, services) = await OpenAsync(options);
        Console.WriteLine($"游戏目录：{settings.MinecraftDir}");

        var versions = services.Games.Installed;
        if (versions.Count == 0)
        {
            Console.WriteLine("没有扫描到版本。");
            return 0;
        }

        Console.WriteLine();
        Console.WriteLine($"{"ID",-34}{"类型",-10}{"加载器",-12}路径");
        foreach (var version in versions)
        {
            var loader = string.IsNullOrEmpty(version.LoaderKey) ? "原版" : version.Loader;
            Console.WriteLine($"{Trim(version.Id, 34),-34}{Trim(version.Type, 10),-10}{Trim(loader, 12),-12}{version.Path}");
        }

        Console.WriteLine();
        Console.WriteLine($"共 {versions.Count} 个版本。");
        return 0;
    }

    private static async Task<int> JavaAsync(Options options)
    {
        var (_, services) = await OpenAsync(options);
        var detected = await services.Java.ScanAsync();
        if (detected.Count == 0)
        {
            Console.WriteLine("没有扫描到 Java。装一个（例如 openjdk-21-jre）再试。");
            return 0;
        }

        Console.WriteLine();
        Console.WriteLine($"{"Java",-60}{"版本",-10}{"架构",-6}");
        foreach (var java in detected)
        {
            var version = java.Usable ? java.Version : (java.Error ?? "不可用");
            Console.WriteLine($"{Trim(java.Path, 60),-60}{Trim(version, 10),-10}{java.Architecture,-6}");
        }

        return 0;
    }

    private static async Task<int> LaunchAsync(string[] positional, Options options)
    {
        if (positional.Length == 0)
        {
            Console.Error.WriteLine("用法：mosslight launch <版本 id|名称>");
            return 1;
        }

        var (settings, services) = await OpenAsync(options);
        var version = FindVersion(services, positional[0]);
        if (version is null)
        {
            return 1;
        }

        var java = services.Java.PickFor(version);
        if (java is null)
        {
            Console.Error.WriteLine($"没有可用的 Java 能启动 {version.Id}（需要 Java {services.Java.RequiredMajor(version)}）。");
            Console.Error.WriteLine("跑 `mosslight java` 看看扫到了什么。");
            return 1;
        }

        var account = new Account(options.User, AccountKind.Offline);
        var request = new LaunchRequest(
            Version: version,
            Account: account,
            Java: java,
            MaxMemoryMb: settings.MaxMemory,
            MinecraftDir: settings.MinecraftDir,
            MinMemoryMb: Math.Min(settings.MinMemory, settings.MaxMemory),
            VersionDir: string.IsNullOrEmpty(version.Path) ? null : version.Path);

        var exited = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnExited(object? sender, int code) => exited.TrySetResult(code);
        services.Launch.GameExited += OnExited;

        try
        {
            var progress = new ConsoleProgress();
            var result = await services.Launch.LaunchAsync(request, progress);
            Console.WriteLine();
            Console.WriteLine(result.Message);
            if (!result.Ok)
            {
                return 1;
            }

            if (!options.Wait)
            {
                Console.WriteLine("游戏在后台运行；加 --wait 可以等它退出。");
                return 0;
            }

            Console.WriteLine("等待游戏退出…（Ctrl+C 只结束本进程，不会杀游戏）");
            var code = await exited.Task;
            Console.WriteLine($"游戏已退出（退出码 {code}）。");
            return code;
        }
        finally
        {
            services.Launch.GameExited -= OnExited;
        }
    }

    private static async Task<int> ScriptAsync(string[] positional, Options options)
    {
        if (positional.Length == 0)
        {
            Console.Error.WriteLine("用法：mosslight script <版本 id|名称> [--out <文件>]");
            return 1;
        }

        var (settings, services) = await OpenAsync(options);
        var version = FindVersion(services, positional[0]);
        if (version is null)
        {
            return 1;
        }

        var java = services.Java.PickFor(version);
        var request = new LaunchRequest(
            Version: version,
            Account: new Account(options.User, AccountKind.Offline),
            Java: java,
            MaxMemoryMb: settings.MaxMemory,
            MinecraftDir: settings.MinecraftDir,
            MinMemoryMb: Math.Min(settings.MinMemory, settings.MaxMemory),
            VersionDir: string.IsNullOrEmpty(version.Path) ? null : version.Path);

        var plan = services.Launch.TryBuildPlan(request, out var error);
        if (plan is null)
        {
            Console.Error.WriteLine($"生成启动计划失败：{error}");
            return 1;
        }

        var isWindows = OperatingSystem.IsWindows();
        var output = options.Out;
        if (string.IsNullOrWhiteSpace(output))
        {
            output = isWindows ? $"mosslight-{SafeName(version.Id)}.bat" : $"mosslight-{SafeName(version.Id)}.sh";
        }

        var text = isWindows ? BuildBatch(plan) : BuildShell(plan);
        File.WriteAllText(output, text, new System.Text.UTF8Encoding(false));

        if (!isWindows)
        {
            try
            {
                var mode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
                           | UnixFileMode.GroupRead | UnixFileMode.GroupExecute
                           | UnixFileMode.OtherRead | UnixFileMode.OtherExecute;
                File.SetUnixFileMode(output, mode);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
                                          or PlatformNotSupportedException)
            {
            }
        }

        Console.WriteLine($"启动脚本：{Path.GetFullPath(output)}");
        Console.WriteLine($"工作目录：{plan.WorkingDirectory}");
        Console.WriteLine($"Java：{plan.Java}");
        Console.WriteLine("注意：脚本里带离线账户参数；换成别的账户要自己改。");
        return 0;
    }

    private static string BuildShell(LaunchPlan plan)
    {
        var builder = new System.Text.StringBuilder();
        builder.AppendLine("#!/usr/bin/env bash");
        builder.AppendLine("set -e");
        builder.AppendLine($"cd {QuoteSh(plan.WorkingDirectory)}");
        builder.AppendLine("exec " + string.Join(" ", plan.Args.Select(QuoteSh)));
        return builder.ToString();
    }

    private static string BuildBatch(LaunchPlan plan)
    {
        var builder = new System.Text.StringBuilder();
        builder.AppendLine("@echo off");
        builder.AppendLine("chcp 65001 >nul");
        builder.AppendLine($"cd /d \"{plan.WorkingDirectory.Replace("%", "%%")}\"");
        builder.AppendLine(string.Join(" ", plan.Args.Select(QuoteBat)));
        return builder.ToString();
    }

    private static string QuoteSh(string value) => "'" + value.Replace("'", "'\\''") + "'";

    private static string QuoteBat(string value)
        => "\"" + value.Replace("%", "%%").Replace("\"", string.Empty) + "\"";

    private static string SafeName(string id)
    {
        var chars = id.Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' or '.' ? c : '_').ToArray();
        return new string(chars);
    }

    private static GameVersion? FindVersion(LauncherServices services, string wanted)
    {
        var installed = services.Games.Installed;
        var version = installed.FirstOrDefault(v => string.Equals(v.Id, wanted, StringComparison.OrdinalIgnoreCase))
                      ?? installed.FirstOrDefault(v => string.Equals(v.Name, wanted, StringComparison.OrdinalIgnoreCase));
        if (version is not null)
        {
            return version;
        }

        Console.Error.WriteLine($"找不到版本「{wanted}」。用 `mosslight list` 看看有哪些。");
        return null;
    }

    private static async Task<(AppSettings Settings, LauncherServices Services)> OpenAsync(Options options)
    {
        var baseDir = AppContext.BaseDirectory;
        var settings = AppSettings.Load(baseDir);

        if (!string.IsNullOrWhiteSpace(options.Dir))
        {
            settings.MinecraftDir = Path.GetFullPath(options.Dir);
        }

        var services = LauncherServices.Production(settings, baseDir);
        if (string.IsNullOrWhiteSpace(settings.MinecraftDir))
        {
            settings.MinecraftDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".minecraft");
        }

        await services.Games.RefreshAsync();
        await services.Java.ScanAsync();
        return (settings, services);
    }

    private static string Trim(string text, int max)
        => text.Length <= max ? text : "…" + text[^(max - 1)..];

    private sealed class ConsoleProgress : IProgress<LaunchProgress>
    {
        public void Report(LaunchProgress value)
            => Console.WriteLine($"[{value.Stage}] {value.Message}");
    }

    private sealed class Options
    {
        public List<string> Positional { get; } = new();

        public string? Dir { get; private set; }

        public string? Out { get; private set; }

        public string User { get; private set; } = "Player";

        public bool Wait { get; private set; }

        public static Options Parse(string[] args)
        {
            var options = new Options();
            for (var i = 0; i < args.Length; i++)
            {
                var arg = args[i];
                switch (arg)
                {
                    case "--dir" or "-d" when i + 1 < args.Length:
                        options.Dir = args[++i];
                        break;
                    case "--out" or "-o" when i + 1 < args.Length:
                        options.Out = args[++i];
                        break;
                    case "--user" or "-u" when i + 1 < args.Length:
                        options.User = args[++i];
                        break;
                    case "--wait" or "-w":
                        options.Wait = true;
                        break;
                    default:
                        options.Positional.Add(arg);
                        break;
                }
            }

            return options;
        }
    }
}
