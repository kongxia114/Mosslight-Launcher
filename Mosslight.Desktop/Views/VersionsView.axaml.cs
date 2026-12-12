using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Mosslight.Core.Services;

namespace Mosslight.Desktop.Views;

public partial class VersionsView : UserControl
{
    private readonly Session _session;
    private readonly Action<GameVersion> _openSettings;
    private readonly Action<GameVersion> _openMods;
    private readonly Action<string> _navigate;
    private readonly Action<string> _setStatus;
    private GameVersion? _selected;

    public VersionsView(Session session, Action<GameVersion> openSettings, Action<GameVersion> openMods,
        Action<string> navigate, Action<string> setStatus)
    {
        _session = session;
        _openSettings = openSettings;
        _openMods = openMods;
        _navigate = navigate;
        _setStatus = setStatus;
        InitializeComponent();
        DirBox.Text = session.Settings.MinecraftDir;
        Fill();
    }

    private void Fill()
    {
        VersionList.Items.Clear();
        var versions = _session.Services.Games.Installed;

        foreach (var version in versions)
        {
            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
            row.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(1, GridUnitType.Star)));

            var icon = VersionIcons.Load(VersionIcons.NameFor(version));
            if (icon is not null)
            {
                var image = new Image
                {
                    Source = icon,
                    Width = 32,
                    Height = 32,
                    Margin = new Thickness(0, 3, 10, 3),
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
                        Text = version.Name,
                        FontSize = 14,
                        FontWeight = FontWeight.SemiBold,
                        Foreground = new SolidColorBrush(Color.Parse("#EDF3EA")),
                    },
                    new TextBlock
                    {
                        Text = $"{(string.IsNullOrEmpty(version.LoaderKey) ? "原版" : version.Loader)} · {version.Type}",
                        FontSize = 11,
                        Foreground = new SolidColorBrush(Color.Parse("#7C8A7A")),
                    },
                },
            };
            Grid.SetColumn(text, 1);
            row.Children.Add(text);

            VersionList.Items.Add(new ListBoxItem { Tag = version, Content = row });
        }

        ListHint.Text = versions.Count == 0
            ? "这个目录下没有扫描到版本（.minecraft/versions 为空）。"
            : $"共 {versions.Count} 个版本。";

        var wanted = _session.CurrentVersion ?? _session.LastVersion();
        if (wanted is not null)
        {
            foreach (var item in VersionList.Items)
            {
                if (item is ListBoxItem { Tag: GameVersion v } && v.Id == wanted.Id)
                {
                    VersionList.SelectedItem = item;
                    break;
                }
            }
        }
    }

    private void OnVersionSelected(object? sender, SelectionChangedEventArgs e)
    {
        _selected = (VersionList.SelectedItem as ListBoxItem)?.Tag as GameVersion;
        if (_selected is null)
        {
            SelectedName.Text = "没有选中版本";
            SelectedMeta.Text = string.Empty;
            JavaLabel.Text = "—";
            PlayButton.IsEnabled = SettingsButton.IsEnabled = FolderButton.IsEnabled = false;
            return;
        }

        _session.CurrentVersion = _selected;
        SelectedName.Text = _selected.Name;
        SelectedMeta.Text = $"{(string.IsNullOrEmpty(_selected.LoaderKey) ? "原版" : _selected.Loader)} · {_selected.Type}\n{_selected.Path}";

        var java = _session.JavaFor(_selected);
        JavaLabel.Text = java is null
            ? $"没检测到可用 Java（需要 Java {_session.Services.Java.RequiredMajor(_selected)}）"
            : $"{java.Version}（Java {java.Major}）\n{java.Path}";

        PlayButton.IsEnabled = java is not null;
        SettingsButton.IsEnabled = true;
        FolderButton.IsEnabled = !string.IsNullOrEmpty(_selected.Path);
        FavoriteButton.IsEnabled = _selected.Path.Length > 0;
        FavoriteButton.Content = _session.Settings.IsFavoriteVersion(_selected.Path) ? "★ 取消收藏" : "☆ 收藏";
    }

    private void OnBackClick(object? sender, RoutedEventArgs e) => _navigate("launch");

    private void OnPlayClick(object? sender, RoutedEventArgs e)
    {
        if (_selected is null)
        {
            return;
        }

        _session.CurrentVersion = _selected;
        _session.Settings.LastVersion = _selected.Id;
        _navigate("launch");
    }

    private void OnModsClick(object? sender, RoutedEventArgs e)
    {
        if (_selected is not null)
        {
            _openMods(_selected);
        }
    }

    private void OnSettingsClick(object? sender, RoutedEventArgs e)
    {
        if (_selected is not null)
        {
            _openSettings(_selected);
        }
    }

    private void OnFavoriteClick(object? sender, RoutedEventArgs e)
    {
        if (_selected is null || _selected.Path.Length == 0)
        {
            return;
        }

        _session.Settings.ToggleFavoriteVersion(_selected.Path);
        FavoriteButton.Content = _session.Settings.IsFavoriteVersion(_selected.Path) ? "★ 取消收藏" : "☆ 收藏";
        _setStatus(_session.Settings.IsFavoriteVersion(_selected.Path)
            ? $"已收藏「{_selected.Name}」。"
            : $"已取消收藏「{_selected.Name}」。");
        Fill();
    }

    private void OnFolderClick(object? sender, RoutedEventArgs e)
    {
        if (_selected is null || string.IsNullOrEmpty(_selected.Path))
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = _selected.Path,
                UseShellExecute = true,
            });
        }
        catch (Exception ex)
        {
            _setStatus("打不开文件夹：" + ex.Message);
        }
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
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        _session.Settings.MinecraftDir = path;
        DirBox.Text = path;
        _session.CurrentVersion = null;
        await ReloadAsync();
    }

    private async void OnRefreshClick(object? sender, RoutedEventArgs e)
    {
        var typed = DirBox.Text?.Trim();
        if (!string.IsNullOrEmpty(typed) && typed != _session.Settings.MinecraftDir)
        {
            _session.Settings.MinecraftDir = typed;
            _session.CurrentVersion = null;
        }

        await ReloadAsync();
    }

    private async Task ReloadAsync()
    {
        _setStatus("正在重新扫描…");
        try
        {
            await _session.RefreshAsync();
            Fill();
            _setStatus($"共 {_session.Services.Games.Installed.Count} 个版本。");
        }
        catch (Exception ex)
        {
            _setStatus("刷新失败：" + ex.Message);
        }
    }
}
