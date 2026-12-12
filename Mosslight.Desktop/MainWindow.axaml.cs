using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Mosslight.Core.Services;
using Mosslight.Desktop.Views;

namespace Mosslight.Desktop;

public partial class MainWindow : Window
{
    private static readonly IBrush ActiveBrush = new SolidColorBrush(Color.Parse("#1F2C21"));
    private static readonly IBrush TransparentBrush = Brushes.Transparent;

    private readonly Button[] _navButtons;
    private Session? _session;

    public MainWindow()
    {
        InitializeComponent();
        LoadBrandAssets();
        _navButtons = new[] { NavLaunch, NavDownload, NavSettings, NavMore };
        Opened += async (_, _) => await StartAsync();
    }

    private void LoadBrandAssets()
    {
        try
        {
            using var logoStream = AssetLoader.Open(new Uri("avares://Mosslight/Assets/icons/logo.png"));
            var logo = new Bitmap(logoStream);
            LogoImage.Source = logo;
            Icon = new WindowIcon(logo);
        }
        catch (Exception)
        {
        }
    }

    private async Task StartAsync()
    {
        _session = Session.TryCreate(out var error);
        if (_session is null)
        {
            SetStatus("初始化失败：" + error);
            PageHost.Content = new PlaceholderView("初始化失败", error ?? "未知错误");
            return;
        }

        AccentTheme.Apply(_session.Settings);
        VersionText.Text = Mosslight.Core.AppInfo.AppVersion;
        SetStatus("正在扫描版本与 Java…");
        try
        {
            await _session.RefreshAsync();
        }
        catch (Exception ex)
        {
            SetStatus("扫描失败：" + ex.Message);
        }

        if (Startup.Page == "version-settings" && _session.LastVersion() is { } target)
        {
            ShowVersionSettings(target);
        }
        else if (Startup.Page == "install")
        {
            _ = ShowInstallFirstAsync();
        }
        else if (Startup.Page == "version-detail" && _session.LastVersion() is { } detailTarget)
        {
            ShowVersionDetail(detailTarget);
        }
        else if (Startup.Page == "mods"
                 && _session.Services.Games.Installed.FirstOrDefault(v => v.Kind == VersionKind.Loader)
                     is { } modVersion)
        {
            ShowMods(modVersion);
        }
        else
        {
            Navigate(Startup.Page is "versions" or "accounts" or "download" or "settings" or "more"
                ? Startup.Page!
                : "launch");
        }

        RefreshAccountCard();
        var javaCount = _session.Services.Java.Detected.Count;
        SetStatus(javaCount == 0
            ? "没有检测到 Java：装一个（sudo apt install openjdk-21-jre）后点刷新。"
            : $"共 {_session.Services.Games.Installed.Count} 个版本，{javaCount} 个 Java。");

        if (!string.IsNullOrWhiteSpace(Startup.ShotPath))
        {
            await Task.Delay(Startup.ShotWait ?? 700);
            CaptureTo(Startup.ShotPath!);
            Close();
        }
    }

    private void Navigate(string key)
    {
        if (_session is null)
        {
            return;
        }

        PageHost.Content = key switch
        {
            "launch" => new LaunchView(_session, Navigate, ShowVersionSettings, SetStatus),
            "versions" => new VersionsView(_session, ShowVersionSettings, ShowMods, Navigate, SetStatus),
            "accounts" => new AccountsView(_session, () => Navigate("launch"), SetStatus),
            "download" => new DownloadView(_session, ShowInstall, SetStatus, Startup.DownloadKey ?? "mc", () => Navigate("versions")),
            "settings" => new SettingsView(_session, () => Navigate("launch"), SetStatus),
            _ => new MoreView(_session, () => Navigate("launch"), SetStatus),
        };

        HighlightNav(key);
        RefreshAccountCard();
    }

    private async Task ShowInstallFirstAsync()
    {
        if (_session is null)
        {
            return;
        }

        try
        {
            var manifest = new Mosslight.Core.Services.Engine.VersionManifest(
                Mosslight.Core.Settings.AppSettings.ResolveConfigDir(AppContext.BaseDirectory));
            var (grouped, _) = await manifest.FetchGroupedAsync();
            if (grouped?.LatestRelease is { } latest)
            {
                ShowInstall(latest);
            }
        }
        catch (Exception)
        {
        }
    }

    private void ShowInstall(Mosslight.Core.Services.Engine.ManifestEntry entry)
    {
        if (_session is null)
        {
            return;
        }

        PageHost.Content = new InstallOptionsView(_session, entry, () => Navigate("download"), SetStatus);
        HighlightNav("download");
    }

    private void ShowMods(GameVersion version) => ShowVersionDetail(version, "mods");

    private void ShowVersionSettings(GameVersion version) => ShowVersionDetail(version, "settings");

    private void ShowVersionDetail(GameVersion version, string tab = "overview")
    {
        if (_session is null)
        {
            return;
        }

        PageHost.Content = new VersionDetailView(
            _session, version, () => Navigate("versions"), SetStatus, tab);
        HighlightNav("versions");
    }

    private void RefreshAccountCard()
    {
        var account = _session?.Services.Accounts.Current;
        if (account is null)
        {
            AccountName.Text = "当前档案";
            AccountKindText.Text = "没有档案";
            AccountInitial.Text = "?";
            return;
        }

        AccountName.Text = account.Name;
        AccountKindText.Text = account.Kind switch
        {
            Mosslight.Core.Services.AccountKind.Offline => "离线档案",
            Mosslight.Core.Services.AccountKind.ThirdParty => "第三方验证",
            _ => "微软账户",
        };
        AccountInitial.Text = account.Name.Length > 0
            ? account.Name[..1].ToUpperInvariant()
            : "?";
    }

    private void HighlightNav(string key)
    {
        var order = new[] { "launch", "download", "settings", "more" };
        for (var i = 0; i < _navButtons.Length; i++)
        {
            _navButtons[i].Background = order[i] == key ? ActiveBrush : TransparentBrush;
        }
    }

    private void OnNavLaunch(object? sender, RoutedEventArgs e) => Navigate("launch");

    private void OnNavDownload(object? sender, RoutedEventArgs e) => Navigate("download");

    private void OnNavSettings(object? sender, RoutedEventArgs e) => Navigate("settings");

    private void OnNavMore(object? sender, RoutedEventArgs e) => Navigate("more");

    private void OnAccountClick(object? sender, RoutedEventArgs e) => Navigate("accounts");

    private void SetStatus(string text) => StatusText.Text = text;

    private void CaptureTo(string path)
    {
        try
        {
            var width = Math.Max(1, (int)Math.Ceiling(Bounds.Width));
            var height = Math.Max(1, (int)Math.Ceiling(Bounds.Height));
            using var bitmap = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96));
            bitmap.Render(this);
            bitmap.Save(path);
            Console.WriteLine($"[shot] {path} {width}x{height}");
        }
        catch (Exception ex)
        {
            Console.WriteLine("[shot] 失败：" + ex.Message);
        }
    }
}
