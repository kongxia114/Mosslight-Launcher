using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Mosslight.Core.Services;
using Mosslight.Core.Services.Engine;

namespace Mosslight.Desktop.Views;

public partial class VersionsView : UserControl
{
    private static readonly IBrush TextBright = new SolidColorBrush(Color.Parse("#EDF3EA"));
    private static readonly IBrush TextDim = new SolidColorBrush(Color.Parse("#7C8A7A"));
    private static readonly IBrush CardBg = new SolidColorBrush(Color.Parse("#151A16"));
    private static readonly IBrush CardBorder = new SolidColorBrush(Color.Parse("#22301F"));

    private readonly Session _session;
    private readonly Action<GameVersion> _openSettings;
    private readonly Action<GameVersion> _openMods;
    private readonly Action<string> _navigate;
    private readonly Action<string> _setStatus;
    private GameVersion? _selected;
    private bool _busy;

    public VersionsView(Session session, Action<GameVersion> openSettings, Action<GameVersion> openMods,
        Action<string> navigate, Action<string> setStatus)
    {
        _session = session;
        _openSettings = openSettings;
        _openMods = openMods;
        _navigate = navigate;
        _setStatus = setStatus;
        InitializeComponent();
        BuildDirs();
        Fill();
    }

    private void BuildDirs()
    {
        DirHost.Children.Clear();
        var dirs = _session.Settings.KnownMinecraftDirs
            .Where(d => !string.IsNullOrWhiteSpace(d))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (dirs.Count == 0)
        {
            dirs.Add(_session.Settings.MinecraftDir);
        }

        foreach (var dir in dirs)
        {
            var isCurrent = string.Equals(dir, _session.Settings.MinecraftDir, StringComparison.OrdinalIgnoreCase);
            var button = new Button
            {
                Content = new StackPanel
                {
                    Children =
                    {
                        new TextBlock
                        {
                            Text = Path.GetFileName(dir.TrimEnd(Path.DirectorySeparatorChar)),
                            FontSize = 12,
                            FontWeight = FontWeight.SemiBold,
                            Foreground = TextBright,
                        },
                        new TextBlock
                        {
                            Text = dir,
                            FontSize = 10,
                            Foreground = TextDim,
                            TextWrapping = TextWrapping.Wrap,
                        },
                    },
                },
                Tag = dir,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(8, 6),
                Background = isCurrent ? new SolidColorBrush(Color.Parse("#1F2C21")) : Brushes.Transparent,
                BorderThickness = new Thickness(0),
            };
            button.Click += async (_, _) =>
            {
                _session.Settings.MinecraftDir = dir;
                _setStatus("切换游戏目录：" + dir);
                await _session.RefreshAsync();
                BuildDirs();
                Fill();
            };
            DirHost.Children.Add(button);
        }

        CurrentDirText.Text = "当前：" + _session.Settings.MinecraftDir;
    }

    private void Fill()
    {
        GroupHost.Children.Clear();
        var versions = _session.Services.Games.Installed;
        ListHint.Text = versions.Count == 0
            ? "这个目录下没有扫描到版本（versions 为空）。"
            : $"共 {versions.Count} 个版本。";

        var favorites = _session.Settings.FavoriteVersionPaths
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var groups = new (string Name, List<GameVersion> Items)[]
        {
            ("收藏夹", versions.Where(v => favorites.Contains(v.Path)).ToList()),
            ("官方版本", versions.Where(v => v.Kind == VersionKind.Vanilla
                                          && !VersionScanner.IsAprilFoolsVersion(v.Id)
                                          && v.Type is "release" or "").ToList()),
            ("不常用版本", versions.Where(v => v.Type is "old_alpha" or "old_beta").ToList()),
            ("愚人节版本", versions.Where(v => VersionScanner.IsAprilFoolsVersion(v.Id)).ToList()),
            ("加载器版本", versions.Where(v => v.Kind == VersionKind.Loader).ToList()),
        };

        if (versions.Any(v => v.Kind == VersionKind.Pack))
        {
            groups = groups.Append(("整合包", versions.Where(v => v.Kind == VersionKind.Pack).ToList()))
                .ToArray();
        }

        foreach (var (name, items) in groups)
        {
            GroupHost.Children.Add(BuildGroup(name, items));
        }

        if (_selected is not null)
        {
            SelectVersion(_selected);
        }
    }

    private Border BuildGroup(string name, List<GameVersion> items)
    {
        var chevron = new Avalonia.Controls.Shapes.Path
        {
            Data = Geometry.Parse("M9,6 L15,12 L9,18"),
            Stroke = TextDim,
            StrokeThickness = 2,
            StrokeJoin = PenLineJoin.Round,
            StrokeLineCap = PenLineCap.Round,
            Width = 12,
            Height = 12,
            Stretch = Stretch.Uniform,
            VerticalAlignment = VerticalAlignment.Center,
            RenderTransformOrigin = new RelativePoint(0.5, 0.5, RelativeUnit.Relative),
            RenderTransform = new RotateTransform(90),
        };

        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
        var chevronHost = new Viewbox { Width = 12, Height = 12, Child = chevron, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(chevronHost, 0);
        header.Children.Add(chevronHost);
        var title = new TextBlock
        {
            Text = name,
            FontSize = 14,
            FontWeight = FontWeight.Bold,
            Foreground = TextBright,
            Margin = new Thickness(10, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(title, 1);
        header.Children.Add(title);
        var count = new TextBlock
        {
            Text = $"共 {items.Count} 个版本",
            FontSize = 11,
            Foreground = TextDim,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(count, 2);
        header.Children.Add(count);

        var headerBorder = new Border
        {
            Padding = new Thickness(14, 10),
            Background = Brushes.Transparent,
            Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand),
            Child = header,
        };

        var body = new StackPanel { Spacing = 2, Margin = new Thickness(6, 0, 6, 8) };
        foreach (var version in items)
        {
            body.Children.Add(BuildRow(version, favorites: _session.Settings.IsFavoriteVersion(version.Path)));
        }

        headerBorder.PointerPressed += (_, _) =>
        {
            body.IsVisible = !body.IsVisible;
            ((RotateTransform)chevron.RenderTransform!).Angle = body.IsVisible ? 90 : 0;
        };

        return new Border
        {
            CornerRadius = new CornerRadius(10),
            Background = CardBg,
            BorderBrush = CardBorder,
            BorderThickness = new Thickness(1),
            Child = new StackPanel { Children = { headerBorder, body } },
        };
    }

    private Button BuildRow(GameVersion version, bool favorites)
    {
        var icon = VersionIcons.Load(VersionIcons.NameFor(version));
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
        if (icon is not null)
        {
            var image = new Image
            {
                Source = icon,
                Width = 28,
                Height = 28,
                Margin = new Thickness(0, 2, 10, 2),
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(image, 0);
            row.Children.Add(image);
        }

        var text = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock
                {
                    Text = (favorites ? "★ " : string.Empty) + version.Name,
                    FontSize = 13,
                    FontWeight = FontWeight.SemiBold,
                    Foreground = TextBright,
                },
                new TextBlock
                {
                    Text = $"{(string.IsNullOrEmpty(version.LoaderKey) ? "原版" : version.Loader)} · {version.Type}",
                    FontSize = 11,
                    Foreground = TextDim,
                },
            },
        };
        Grid.SetColumn(text, icon is null ? 0 : 1);
        row.Children.Add(text);

        var button = new Button
        {
            Content = row,
            Tag = version,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(8, 6),
        };
        button.Click += (_, _) => SelectVersion(version);
        return button;
    }

    private void SelectVersion(GameVersion version)
    {
        _selected = version;
        DetailName.Text = version.Name;
        DetailPath.Text = version.Path;
        var java = _session.JavaFor(version);
        DetailJava.Text = java is null
            ? $"没有可用的 Java（需要 Java {_session.Services.Java.RequiredMajor(version)}）"
            : $"Java {java.Major} · {java.Version}\n{java.Path}";

        PlayButton.IsEnabled = java is not null;
        SettingsButton.IsEnabled = true;
        ModsButton.IsEnabled = version.Kind == VersionKind.Loader;
        FavoriteButton.IsEnabled = version.Path.Length > 0;
        FolderButton.IsEnabled = version.Path.Length > 0;
        FavoriteButton.Content = _session.Settings.IsFavoriteVersion(version.Path)
            ? "★ 取消收藏"
            : "☆ 收藏";
        HintText.Text = version.Kind == VersionKind.Loader
            ? "这个版本装了加载器，可以管理 mods。"
            : "原版版本不能管理 mods（先装加载器）。";
    }

    private async void OnPlayClick(object? sender, RoutedEventArgs e)
    {
        if (_selected is null || _busy)
        {
            return;
        }

        _busy = true;
        PlayButton.IsEnabled = false;
        PlayButton.Content = "正在启动…";
        try
        {
            var progress = new Progress<LaunchProgress>(p =>
                Dispatcher.UIThread.Post(() => HintText.Text = p.Message));
            var result = await _session.LaunchAsync(_selected, progress);
            HintText.Text = result.Message;
            _setStatus(result.Message);
        }
        catch (Exception ex)
        {
            HintText.Text = "启动失败：" + ex.Message;
        }
        finally
        {
            _busy = false;
            PlayButton.Content = "启动这个版本";
            PlayButton.IsEnabled = true;
        }
    }

    private void OnSettingsClick(object? sender, RoutedEventArgs e)
    {
        if (_selected is not null)
        {
            _openSettings(_selected);
        }
    }

    private void OnModsClick(object? sender, RoutedEventArgs e)
    {
        if (_selected is not null)
        {
            _openMods(_selected);
        }
    }

    private void OnFavoriteClick(object? sender, RoutedEventArgs e)
    {
        if (_selected is null)
        {
            return;
        }

        _session.Settings.ToggleFavoriteVersion(_selected.Path);
        Fill();
        SelectVersion(_selected);
    }

    private void OnFolderClick(object? sender, RoutedEventArgs e)
    {
        if (_selected is null || _selected.Path.Length == 0)
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo { FileName = _selected.Path, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            HintText.Text = "打不开文件夹：" + ex.Message;
        }
    }

    private async void OnAddDirClick(object? sender, RoutedEventArgs e)
    {
        var storage = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (storage is null)
        {
            return;
        }

        var folders = await storage.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "选择 .minecraft 目录",
            AllowMultiple = false,
        });
        var path = folders.FirstOrDefault()?.TryGetLocalPath();
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        _session.Settings.RememberMinecraftDir(path);
        _session.Settings.MinecraftDir = path;
        await _session.RefreshAsync();
        BuildDirs();
        Fill();
    }

    private async void OnImportModpackClick(object? sender, RoutedEventArgs e)
    {
        var storage = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (storage is null)
        {
            return;
        }

        var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "选择整合包",
            AllowMultiple = false,
            FileTypeFilter = new[] { new FilePickerFileType("Modrinth 整合包") { Patterns = new[] { "*.mrpack" } } },
        });
        var file = files.FirstOrDefault()?.TryGetLocalPath();
        if (string.IsNullOrWhiteSpace(file))
        {
            return;
        }

        HintText.Text = "正在安装整合包…";
        try
        {
            var progress = new Progress<LaunchProgress>(p =>
                Dispatcher.UIThread.Post(() => HintText.Text = p.Message));
            var result = await _session.Services.Modpacks.InstallAsync(
                new ModpackInstallRequest(file, _session.Settings.MinecraftDir), progress);
            HintText.Text = result.Message;
            await _session.RefreshAsync();
            Fill();
        }
        catch (Exception ex)
        {
            HintText.Text = "导入失败：" + ex.Message;
        }
    }

    private async void OnRefreshClick(object? sender, RoutedEventArgs e)
    {
        await _session.RefreshAsync();
        Fill();
    }

    private void OnBackClick(object? sender, RoutedEventArgs e) => _navigate("launch");
}
