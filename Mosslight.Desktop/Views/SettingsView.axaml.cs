using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Mosslight.Core.Localization;
using Mosslight.Core.Services.Engine;

namespace Mosslight.Desktop.Views;

public partial class SettingsView : UserControl
{
    private readonly Session _session;
    private readonly Action _back;
    private readonly Action<string> _setStatus;
    private readonly List<string> _languages = new();

    public SettingsView(Session session, Action back, Action<string> setStatus)
    {
        _session = session;
        _back = back;
        _setStatus = setStatus;
        InitializeComponent();
        FillLanguages();
        FillSources();
        LoadValues();
        FillJavas();
        FillAccents();
        AboutText.Text = $"Mosslight Launcher 2（Linux 版）· 版本 {Mosslight.Core.AppInfo.AppVersion}\n" +
                         "本软件以 MIT 许可证分发；不是 Minecraft 官方产品，与 Mojang / Microsoft 无隶属关系。";
    }

    private void FillLanguages()
    {
        foreach (var code in Localizer.AvailableLanguages())
        {
            _languages.Add(code);
            LanguageCombo.Items.Add($"{Localizer.LanguageName(code)}（{code}）");
        }
    }

    private void FillSources()
    {
        SourceCombo.Items.Add("自动（镜像优先，官方兜底）");
        SourceCombo.Items.Add("只用官方源");
        SourceCombo.Items.Add("只用 BMCLAPI");
        SourceCombo.Items.Add("双流并发（官方 + BMCLAPI）");
    }

    private void LoadValues()
    {
        var settings = _session.Settings;
        DirBox.Text = settings.MinecraftDir;
        MinMemoryBox.Text = settings.MinMemory.ToString();
        MaxMemoryBox.Text = settings.MaxMemory.ToString();
        ThreadsBox.Text = settings.DownloadThreads.ToString();
        SourceCombo.SelectedIndex = (int)settings.DownloadSource;
        BackgroundBox.Text = settings.BackgroundImage;

        var index = _languages.FindIndex(c => string.Equals(c, settings.Language, StringComparison.OrdinalIgnoreCase));
        if (index < 0)
        {
            index = _languages.FindIndex(c => string.Equals(c,
                Localizer.ResolveLanguage(settings), StringComparison.OrdinalIgnoreCase));
        }

        LanguageCombo.SelectedIndex = index >= 0 ? index : 0;
    }

    private async void OnBrowseClick(object? sender, RoutedEventArgs e)
    {
        var storage = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (storage is null)
        {
            return;
        }

        var folders = await storage.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "选择游戏目录（.minecraft）",
            AllowMultiple = false,
        });

        var path = folders.FirstOrDefault()?.TryGetLocalPath();
        if (!string.IsNullOrWhiteSpace(path))
        {
            DirBox.Text = path;
        }
    }

    private void FillAccents()
    {
        AccentHost.Children.Clear();
        foreach (var (name, hex) in AccentTheme.Presets)
        {
            var isCurrent = string.Equals(
                _session.Settings.AccentColor, hex, StringComparison.OrdinalIgnoreCase);
            var button = new Button
            {
                Content = new StackPanel
                {
                    Orientation = Avalonia.Layout.Orientation.Horizontal,
                    Spacing = 6,
                    Children =
                    {
                        new Border
                        {
                            Width = 14,
                            Height = 14,
                            CornerRadius = new Avalonia.CornerRadius(7),
                            Background = new Avalonia.Media.SolidColorBrush(
                                Avalonia.Media.Color.Parse(hex)),
                            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                        },
                        new TextBlock
                        {
                            Text = name + (isCurrent ? " ✓" : string.Empty),
                            FontSize = 12,
                            Foreground = new Avalonia.Media.SolidColorBrush(
                                Avalonia.Media.Color.Parse("#D6E0D2")),
                            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                        },
                    },
                },
                Margin = new Avalonia.Thickness(0, 4, 8, 4),
                Padding = new Avalonia.Thickness(10, 6),
                BorderThickness = new Avalonia.Thickness(1),
                BorderBrush = isCurrent
                    ? new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse(hex))
                    : new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#22301F")),
                Background = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#101512")),
            };
            button.Click += (_, _) =>
            {
                AccentTheme.Set(_session.Settings, hex);
                FillAccents();
        AboutText.Text = $"Mosslight Launcher 2（Linux 版）· 版本 {Mosslight.Core.AppInfo.AppVersion}\n" +
                         "本软件以 MIT 许可证分发；不是 Minecraft 官方产品，与 Mojang / Microsoft 无隶属关系。";
                Hint.Text = "主题色已切换：" + name;
            };
            AccentHost.Children.Add(button);
        }
    }

    private void FillJavas()
    {
        JavaList.Items.Clear();
        foreach (var java in _session.Services.Java.Detected)
        {
            JavaList.Items.Add(new ListBoxItem
            {
                Content = new TextBlock
                {
                    Text = $"Java {java.Major} · {java.Version} · {java.Path}",
                    FontSize = 12,
                    Foreground = new Avalonia.Media.SolidColorBrush(
                        Avalonia.Media.Color.Parse(java.Major > 0 ? "#C9D6C4" : "#7C8A7A")),
                },
            });
        }

        JavaHint.Text = _session.Services.Java.Detected.Count == 0
            ? "没有检测到 Java：装一个（sudo apt install openjdk-21-jre）或手动添加路径。"
            : $"共检测到 {_session.Services.Java.Detected.Count} 个 Java。";
    }

    private async void OnAddJavaClick(object? sender, RoutedEventArgs e)
    {
        var path = (JavaPathBox.Text ?? string.Empty).Trim();
        if (path.Length == 0)
        {
            JavaHint.Text = "先填 java 可执行文件的完整路径。";
            return;
        }

        try
        {
            var runtime = await _session.Services.Java.AddCustomAsync(path);
            JavaHint.Text = runtime is null
                ? "这个路径读不出 Java 版本，确认是不是 bin/java。"
                : $"已添加 Java {runtime.Major}：{runtime.Path}";
            JavaPathBox.Text = string.Empty;
            FillJavas();
        FillAccents();
        AboutText.Text = $"Mosslight Launcher 2（Linux 版）· 版本 {Mosslight.Core.AppInfo.AppVersion}\n" +
                         "本软件以 MIT 许可证分发；不是 Minecraft 官方产品，与 Mojang / Microsoft 无隶属关系。";
        }
        catch (Exception ex)
        {
            JavaHint.Text = "添加失败：" + ex.Message;
        }
    }

    private async void OnRescanJavaClick(object? sender, RoutedEventArgs e)
    {
        JavaHint.Text = "正在重新扫描 Java…";
        try
        {
            await _session.Services.Java.ScanAsync();
            FillJavas();
        FillAccents();
        AboutText.Text = $"Mosslight Launcher 2（Linux 版）· 版本 {Mosslight.Core.AppInfo.AppVersion}\n" +
                         "本软件以 MIT 许可证分发；不是 Minecraft 官方产品，与 Mojang / Microsoft 无隶属关系。";
        }
        catch (Exception ex)
        {
            JavaHint.Text = "扫描失败：" + ex.Message;
        }
    }

    private async void OnPickBackgroundClick(object? sender, RoutedEventArgs e)
    {
        var storage = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (storage is null)
        {
            return;
        }

        var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "选择背景图",
            AllowMultiple = false,
            FileTypeFilter = new[]
            {
                new FilePickerFileType("图片") { Patterns = new[] { "*.png", "*.jpg", "*.jpeg", "*.webp" } },
            },
        });
        var path = files.FirstOrDefault()?.TryGetLocalPath();
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        _session.Settings.BackgroundImage = path;
        BackgroundBox.Text = path;
        Hint.Text = "背景图已保存，回到启动页即可看到。";
    }

    private void OnClearBackgroundClick(object? sender, RoutedEventArgs e)
    {
        _session.Settings.BackgroundImage = string.Empty;
        BackgroundBox.Text = string.Empty;
        Hint.Text = "已清除背景图。";
    }

    private void OnSaveClick(object? sender, RoutedEventArgs e)
    {
        var settings = _session.Settings;

        var dir = (DirBox.Text ?? string.Empty).Trim();
        if (dir.Length > 0)
        {
            settings.MinecraftDir = dir;
        }

        if (int.TryParse((MinMemoryBox.Text ?? string.Empty).Trim(), out var min) && min > 0)
        {
            settings.MinMemory = min;
        }

        if (int.TryParse((MaxMemoryBox.Text ?? string.Empty).Trim(), out var max) && max > 0)
        {
            settings.MaxMemory = Math.Max(max, settings.MinMemory);
        }

        if (int.TryParse((ThreadsBox.Text ?? string.Empty).Trim(), out var threads) && threads > 0)
        {
            settings.DownloadThreads = threads;
        }

        if (SourceCombo.SelectedIndex >= 0)
        {
            settings.DownloadSource = (DownloadSourceMode)SourceCombo.SelectedIndex;
        }

        if (LanguageCombo.SelectedIndex >= 0 && LanguageCombo.SelectedIndex < _languages.Count)
        {
            var code = _languages[LanguageCombo.SelectedIndex];
            settings.Language = code;
            Localizer.SetLanguage(code);
        }

        Hint.Text = "已保存。语言切换会立即生效（少数文案要重开窗口）。";
        _setStatus("设置已保存。");
    }

    private void ShowTab(string key)
    {
        StartPanel.IsVisible = key == "start";
        AppearancePanel.IsVisible = key == "appearance";
        OtherPanel.IsVisible = key == "other";

        var active = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse("#1F2C21"));
        var Idle = Avalonia.Media.Brushes.Transparent;
        TabStart.Background = key == "start" ? active : Idle;
        TabAppearance.Background = key == "appearance" ? active : Idle;
        TabOther.Background = key == "other" ? active : Idle;
    }

    private void OnTabStart(object? sender, RoutedEventArgs e) => ShowTab("start");

    private void OnTabAppearance(object? sender, RoutedEventArgs e) => ShowTab("appearance");

    private void OnTabOther(object? sender, RoutedEventArgs e) => ShowTab("other");

    private void OnBackClick(object? sender, RoutedEventArgs e) => _back();
}
