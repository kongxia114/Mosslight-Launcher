using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Mosslight.Core.Services;
using Mosslight.Core.Settings;

namespace Mosslight.Desktop;

public partial class MainWindow : Window
{
    private AppSettings? _settings;
    private LauncherServices? _services;
    private GameVersion? _selected;
    private bool _busy;

    public MainWindow()
    {
        InitializeComponent();
        Opened += async (_, _) => await LoadAsync();
    }

    private async Task LoadAsync()
    {
        try
        {
            var baseDir = AppContext.BaseDirectory;
            _settings = AppSettings.Load(baseDir);
            _services = LauncherServices.Production(_settings, baseDir);

            if (string.IsNullOrWhiteSpace(_settings.MinecraftDir))
            {
                _settings.MinecraftDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".minecraft");
            }

            GameDirBox.Text = _settings.MinecraftDir;
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            Status("初始化失败：" + ex.Message);
        }
    }

    private async Task RefreshAsync()
    {
        if (_settings is null || _services is null)
        {
            return;
        }

        Status("正在扫描版本和 Java…");
        try
        {
            await _services.Games.RefreshAsync();
            await _services.Java.ScanAsync();
        }
        catch (Exception ex)
        {
            Status("扫描失败：" + ex.Message);
        }

        VersionList.Items.Clear();
        foreach (var version in _services.Games.Installed)
        {
            VersionList.Items.Add(new ListBoxItem
            {
                Tag = version,
                Content = new StackPanel
                {
                    Children =
                    {
                        new TextBlock
                        {
                            Text = version.Name,
                            FontSize = 14,
                            FontWeight = FontWeight.SemiBold,
                            Foreground = new SolidColorBrush(Color.Parse("#EDF3EA")),
                        },
                        new TextBlock
                        {
                            Text = string.IsNullOrEmpty(version.LoaderKey) ? version.Type : version.Loader,
                            FontSize = 11,
                            Foreground = new SolidColorBrush(Color.Parse("#7C8A7A")),
                        },
                    },
                },
            });
        }

        var javas = _services.Java.Detected;
        if (javas.Count == 0)
        {
            JavaText.Text = "没检测到 Java。装一个再刷新：sudo apt install openjdk-21-jre";
            JavaText.Foreground = new SolidColorBrush(Color.Parse("#E0B341"));
            EnvBanner.Text = "缺少 Java 21：在终端执行 sudo apt install openjdk-21-jre，然后点「刷新」。";
            EnvBanner.IsVisible = true;
        }
        else
        {
            var best = javas.FirstOrDefault(j => j.Usable) ?? javas[0];
            JavaText.Text = $"{best.Version}（Java {best.Major}，{best.Architecture}）\n{best.Path}";
            JavaText.Foreground = new SolidColorBrush(Color.Parse("#D6E0D2"));
            EnvBanner.IsVisible = false;
        }

        Status($"共 {_services.Games.Installed.Count} 个版本，{javas.Count} 个 Java。");
        UpdateLaunchState();
    }

    private void OnVersionSelected(object? sender, SelectionChangedEventArgs e)
    {
        _selected = (VersionList.SelectedItem as ListBoxItem)?.Tag as GameVersion;
        if (_selected is null)
        {
            SelectedName.Text = "没有选中版本";
            SelectedMeta.Text = string.Empty;
            UpdateLaunchState();
            return;
        }

        SelectedName.Text = _selected.Name;
        SelectedMeta.Text = $"{(string.IsNullOrEmpty(_selected.LoaderKey) ? "原版" : _selected.Loader)} · {_selected.Type}\n{_selected.Path}";
        UpdateLaunchState();
    }

    private void UpdateLaunchState()
    {
        var java = _services?.Java.PickFor(_selected!);
        LaunchButton.IsEnabled = !_busy && _selected is not null && java is not null;
    }

    private void Status(string text) => StatusText.Text = text;

    private async void OnBrowseClick(object? sender, RoutedEventArgs e)
    {
        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "选择游戏目录（.minecraft）",
            AllowMultiple = false,
        });

        var folder = folders.FirstOrDefault();
        var path = folder?.TryGetLocalPath();
        if (string.IsNullOrWhiteSpace(path) || _settings is null || _services is null)
        {
            return;
        }

        GameDirBox.Text = path;
        _settings.MinecraftDir = path;
        _selected = null;
        await RefreshAsync();
    }

    private async void OnRefreshClick(object? sender, RoutedEventArgs e)
    {
        if (_settings is null || _services is null)
        {
            return;
        }

        var typed = GameDirBox.Text?.Trim();
        if (!string.IsNullOrEmpty(typed) && typed != _settings.MinecraftDir)
        {
            _settings.MinecraftDir = typed;
            _selected = null;
        }

        await RefreshAsync();
    }

    private async void OnLaunchClick(object? sender, RoutedEventArgs e)
    {
        if (_busy || _selected is null || _settings is null || _services is null)
        {
            return;
        }

        var java = _services.Java.PickFor(_selected);
        if (java is null)
        {
            Status("没有可用的 Java 能启动这个版本。");
            return;
        }

        _busy = true;
        LaunchButton.IsEnabled = false;
        LaunchButton.Content = "正在启动…";

        try
        {
            var request = new LaunchRequest(
                Version: _selected,
                Account: new Account("Player", AccountKind.Offline),
                Java: java,
                MaxMemoryMb: _settings.MaxMemory,
                MinecraftDir: _settings.MinecraftDir,
                MinMemoryMb: Math.Min(_settings.MinMemory, _settings.MaxMemory),
                VersionDir: string.IsNullOrEmpty(_selected.Path) ? null : _selected.Path);

            var progress = new Progress<LaunchProgress>(p =>
            {
                var text = $"{p.Stage}：{p.Message}";
                Dispatcher.UIThread.Post(() => Status(text));
            });

            var result = await _services.Launch.LaunchAsync(request, progress);
            Status(result.Message);
        }
        catch (Exception ex)
        {
            Status("启动失败：" + ex.Message);
        }
        finally
        {
            _busy = false;
            LaunchButton.Content = "启动游戏";
            UpdateLaunchState();
        }
    }
}
