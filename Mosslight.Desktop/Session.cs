using Mosslight.Core.Services;
using Mosslight.Core.Services.Engine;
using Mosslight.Core.Settings;

namespace Mosslight.Desktop;

public sealed class Session
{
    private Session(AppSettings settings, LauncherServices services)
    {
        Settings = settings;
        Services = services;
    }

    public AppSettings Settings { get; }

    public LauncherServices Services { get; }

    public GameVersion? CurrentVersion { get; set; }

    public static Session? TryCreate(out string? error)
    {
        try
        {
            var baseDir = AppContext.BaseDirectory;
            var settings = AppSettings.Load(baseDir);
            var services = LauncherServices.Production(settings, baseDir);

            if (!string.IsNullOrWhiteSpace(Startup.Dir))
            {
                settings.MinecraftDir = Path.GetFullPath(Startup.Dir);
            }

            if (string.IsNullOrWhiteSpace(settings.MinecraftDir))
            {
                settings.MinecraftDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".minecraft");
            }

            error = null;
            return new Session(settings, services);
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return null;
        }
    }

    public async Task RefreshAsync()
    {
        await Services.Games.RefreshAsync();
        await Services.Java.ScanAsync();
    }

    public JavaRuntime? JavaFor(GameVersion version) => Services.Java.PickFor(version);

    public Task<LaunchResult> LaunchAsync(GameVersion version, IProgress<LaunchProgress> progress)
    {
        var java = JavaFor(version)
                   ?? throw new InvalidOperationException(
                       $"没有可用的 Java 能启动 {version.Name}（需要 Java {Services.Java.RequiredMajor(version)}）");

        var request = new LaunchRequest(
            Version: version,
            Account: Services.Accounts.Current ?? new Account("Player", AccountKind.Offline),
            Java: java,
            MaxMemoryMb: Settings.MaxMemory,
            MinecraftDir: Settings.MinecraftDir,
            MinMemoryMb: Math.Min(Settings.MinMemory, Settings.MaxMemory),
            VersionDir: string.IsNullOrEmpty(version.Path) ? null : version.Path);

        return Services.Launch.LaunchAsync(request, progress);
    }

    public LaunchPlan? BuildLaunchPlan(GameVersion version, out string? error)
    {
        var java = JavaFor(version);
        if (java is null)
        {
            error = $"没有可用的 Java 能启动 {version.Name}（需要 Java {Services.Java.RequiredMajor(version)}）";
            return null;
        }

        var request = new LaunchRequest(
            Version: version,
            Account: Services.Accounts.Current ?? new Account("Player", AccountKind.Offline),
            Java: java,
            MaxMemoryMb: Settings.MaxMemory,
            MinecraftDir: Settings.MinecraftDir,
            MinMemoryMb: Math.Min(Settings.MinMemory, Settings.MaxMemory),
            VersionDir: string.IsNullOrEmpty(version.Path) ? null : version.Path);

        return Services.Launch.TryBuildPlan(request, out error);
    }

    public GameVersion? LastVersion()
        => Services.Games.Installed.FirstOrDefault(
               v => string.Equals(v.Id, Settings.LastVersion, StringComparison.OrdinalIgnoreCase))
           ?? Services.Games.Installed.FirstOrDefault();
}
