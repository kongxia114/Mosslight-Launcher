using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Mosslight.Core.Services;

namespace Mosslight.Desktop.Views;

public partial class LaunchView : UserControl
{
    private readonly Session _session;
    private readonly Action<string> _navigate;
    private readonly Action<string> _setStatus;
    private bool _busy;

    public LaunchView(Session session, Action<string> navigate, Action<string> setStatus)
    {
        _session = session;
        _navigate = navigate;
        _setStatus = setStatus;
        InitializeComponent();
        Refresh();
    }

    public void Refresh()
    {
        var version = _session.CurrentVersion ?? _session.LastVersion();
        _session.CurrentVersion = version;

        if (version is null)
        {
            HeroName.Text = "没有可用版本";
            HeroMeta.Text = "把版本放进游戏目录（工具栏「版本管理」里可以刷新），或先去 Windows 版装好版本。";
            VersionLabel.Text = _session.Settings.MinecraftDir;
            PlayButton.IsEnabled = false;
            return;
        }

        PlayButton.IsEnabled = !_busy;
        HeroName.Text = version.Name;
        HeroMeta.Text = $"{(string.IsNullOrEmpty(version.LoaderKey) ? "原版" : version.Loader)} · {version.Type}\n{version.Path}";
        VersionLabel.Text = _session.Settings.MinecraftDir;

        var java = _session.JavaFor(version);
        if (java is null)
        {
            JavaLabel.Text = "没检测到可用的 Java";
            EnvHint.Text = $"这个版本需要 Java {_session.Services.Java.RequiredMajor(version)}。在终端执行：sudo apt install openjdk-21-jre，然后回「版本管理」点刷新。";
            EnvHint.IsVisible = true;
            PlayButton.IsEnabled = false;
        }
        else
        {
            JavaLabel.Text = $"{java.Version}（Java {java.Major}，{java.Architecture}）\n{java.Path}";
            EnvHint.IsVisible = false;
        }

        StopButton.IsVisible = _session.Services.Launch.IsRunning;
        VersionLabel.Text = $"{_session.Settings.MinecraftDir}";
    }

    private async void OnPlayClick(object? sender, RoutedEventArgs e)
    {
        var version = _session.CurrentVersion;
        if (version is null || _busy)
        {
            return;
        }

        _busy = true;
        PlayButton.IsEnabled = false;
        PlayButton.Content = "正在启动…";
        _setStatus("准备启动 " + version.Name);

        try
        {
            var progress = new Progress<LaunchProgress>(p =>
                Dispatcher.UIThread.Post(() => _setStatus($"{p.Stage}：{p.Message}")));

            var result = await _session.LaunchAsync(version, progress);
            _setStatus(result.Message);
        }
        catch (Exception ex)
        {
            _setStatus("启动失败：" + ex.Message);
        }
        finally
        {
            _busy = false;
            PlayButton.Content = "启动游戏";
            Refresh();
        }
    }

    private void OnStopClick(object? sender, RoutedEventArgs e)
    {
        _session.Services.Launch.Stop();
        _setStatus("已请求结束游戏。");
        Refresh();
    }
}
