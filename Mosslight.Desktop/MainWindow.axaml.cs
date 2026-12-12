using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Interactivity;
using Avalonia.Media;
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
        _navButtons = new[] { NavLaunch, NavVersions, NavAccounts, NavSettings, NavMore };
        Opened += async (_, _) => await StartAsync();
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
        else
        {
            Navigate(Startup.Page is "versions" or "accounts" or "settings" or "more" ? Startup.Page! : "launch");
        }
        var javaCount = _session.Services.Java.Detected.Count;
        SetStatus(javaCount == 0
            ? "没有检测到 Java：装一个（sudo apt install openjdk-21-jre）后点刷新。"
            : $"共 {_session.Services.Games.Installed.Count} 个版本，{javaCount} 个 Java。");

        if (!string.IsNullOrWhiteSpace(Startup.ShotPath))
        {
            await Task.Delay(700);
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
            "launch" => new LaunchView(_session, Navigate, SetStatus),
            "versions" => new VersionsView(_session, ShowVersionSettings, Navigate, SetStatus),
            "accounts" => new AccountsView(_session, SetStatus),
            "settings" => new PlaceholderView("设置", "设置页还在 W2/W3 里搬，先到「版本管理 → 版本设置」改启动参数。"),
            _ => new PlaceholderView("更多", "更多页面（日志 / 关于 / 个性化）在 W3 里补。"),
        };

        HighlightNav(key);
    }

    private void ShowVersionSettings(GameVersion version)
    {
        if (_session is null)
        {
            return;
        }

        PageHost.Content = new VersionSettingsView(_session, version, () => Navigate("versions"), SetStatus);
        HighlightNav("versions");
    }

    private void HighlightNav(string key)
    {
        var order = new[] { "launch", "versions", "accounts", "settings", "more" };
        for (var i = 0; i < _navButtons.Length; i++)
        {
            _navButtons[i].Background = order[i] == key ? ActiveBrush : TransparentBrush;
        }
    }

    private void OnNavLaunch(object? sender, RoutedEventArgs e) => Navigate("launch");

    private void OnNavVersions(object? sender, RoutedEventArgs e) => Navigate("versions");

    private void OnNavAccounts(object? sender, RoutedEventArgs e) => Navigate("accounts");

    private void OnNavSettings(object? sender, RoutedEventArgs e) => Navigate("settings");

    private void OnNavMore(object? sender, RoutedEventArgs e) => Navigate("more");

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
