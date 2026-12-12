using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Mosslight.Core.Services;

namespace Mosslight.Desktop.Views;

public partial class LaunchView : UserControl
{
    private readonly Session _session;
    private readonly Action<string> _navigate;
    private readonly Action<GameVersion> _openSettings;
    private readonly Action<string> _setStatus;
    private bool _busy;

    public LaunchView(Session session, Action<string> navigate, Action<GameVersion> openSettings,
        Action<string> setStatus)
    {
        _session = session;
        _navigate = navigate;
        _openSettings = openSettings;
        _setStatus = setStatus;
        InitializeComponent();
        ApplyBackground();
        Refresh();
    }

    private void ApplyBackground()
    {
        var path = _session.Settings.BackgroundImage;
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return;
        }

        try
        {
            using var stream = File.OpenRead(path);
            BackdropImage.Source = new Bitmap(stream);
            BackdropImage.IsVisible = true;
            DimOverlay.IsVisible = true;
            DimOverlay.Opacity = Math.Clamp(_session.Settings.BackgroundDim / 255.0, 0, 1);
        }
        catch (Exception)
        {
        }
    }

    public void Refresh()
    {
        var version = _session.CurrentVersion ?? _session.LastVersion();
        _session.CurrentVersion = version;

        if (version is null)
        {
            PlayTitle.Text = "启动游戏";
            PlaySubtitle.Text = "没有可用版本";
            PlayButton.IsEnabled = false;
            VersionSettingsButton.IsEnabled = false;
            HintText.Text = "把版本放进游戏目录，或在「选择版本」里刷新。";
            HintText.IsVisible = true;
            return;
        }

        PlayTitle.Text = _session.Services.Launch.IsRunning ? "结束游戏" : "启动游戏";
        PlaySubtitle.Text = version.Name;
        PlayButton.IsEnabled = true;
        VersionSettingsButton.IsEnabled = true;

        var java = _session.JavaFor(version);
        if (java is null)
        {
            PlayButton.IsEnabled = false;
            HintText.Text = $"没检测到可用的 Java（需要 Java {_session.Services.Java.RequiredMajor(version)}）。" +
                            "在终端执行：sudo apt install openjdk-21-jre，然后到「选择版本」里点刷新。";
            HintText.IsVisible = true;
        }
        else
        {
            HintText.IsVisible = false;
            ProgressText.Text = $"Java {java.Major} · {java.Version}";
        }
    }

    private async void OnPlayClick(object? sender, RoutedEventArgs e)
    {
        if (_session.Services.Launch.IsRunning)
        {
            _session.Services.Launch.Stop();
            _setStatus("已请求结束游戏。");
            Refresh();
            return;
        }

        var version = _session.CurrentVersion;
        if (version is null || _busy)
        {
            return;
        }

        _busy = true;
        PlayButton.IsEnabled = false;
        PlayTitle.Text = "正在启动…";
        _setStatus("准备启动 " + version.Name);

        try
        {
            var progress = new Progress<LaunchProgress>(p =>
                Dispatcher.UIThread.Post(() =>
                {
                    ProgressText.Text = p.Message;
                    _setStatus($"{p.Stage}：{p.Message}");
                }));

            var result = await _session.LaunchAsync(version, progress);
            _setStatus(result.Message);
            ProgressText.Text = result.Message;
        }
        catch (Exception ex)
        {
            _setStatus("启动失败：" + ex.Message);
            ProgressText.Text = ex.Message;
        }
        finally
        {
            _busy = false;
            Refresh();
        }
    }

    private void OnPickVersionClick(object? sender, RoutedEventArgs e) => _navigate("versions");

    private void OnVersionSettingsClick(object? sender, RoutedEventArgs e)
    {
        if (_session.CurrentVersion is { } version)
        {
            _openSettings(version);
        }
        else
        {
            _navigate("versions");
        }
    }
}
