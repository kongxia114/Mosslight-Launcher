using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Mosslight.Core.Services;
using Mosslight.Core.Services.Engine;
using Mosslight.Core.Settings;

namespace Mosslight.Desktop.Views;

public partial class DownloadView : UserControl
{
    private readonly Session _session;
    private readonly Action<string> _setStatus;
    private readonly VersionManifest _manifest;
    private GroupedVersions? _grouped;
    private ManifestEntry? _selected;
    private LoaderRow? _loader;
    private IReadOnlyList<LoaderVersion> _loaderVersions = Array.Empty<LoaderVersion>();
    private bool _busy;

    public DownloadView(Session session, Action<string> setStatus)
    {
        _session = session;
        _setStatus = setStatus;
        _manifest = new VersionManifest(AppSettings.ResolveConfigDir(AppContext.BaseDirectory));
        InitializeComponent();
        InstallTarget.Text = session.Settings.MinecraftDir;
        _ = LoadAsync();
    }

    private async Task LoadAsync()
    {
        StatusLine.Text = "正在获取版本清单…";
        try
        {
            var (grouped, info) = await _manifest.FetchGroupedAsync();
            if (grouped is null)
            {
                StatusLine.Text = "获取不到版本清单：" + info.Error + "（检查网络 / 代理后点「刷新清单」）";
                return;
            }

            _grouped = grouped;
            FillGroups();
            StatusLine.Text = info.Stale ? "清单来自缓存（可能不是最新的）。" : "清单已更新。";
        }
        catch (Exception ex)
        {
            StatusLine.Text = "获取清单失败：" + ex.Message;
        }
    }

    private void FillGroups()
    {
        GroupList.Items.Clear();
        if (_grouped is null)
        {
            return;
        }

        foreach (var (name, items) in _grouped.Groups)
        {
            GroupList.Items.Add(new ListBoxItem
            {
                Tag = items,
                Content = new TextBlock
                {
                    Text = $"{name}（{items.Count}）",
                    FontSize = 13,
                    Foreground = new SolidColorBrush(Color.Parse("#D6E0D2")),
                },
            });
        }

        if (GroupList.Items.Count > 0)
        {
            GroupList.SelectedIndex = 0;
        }
    }

    private void OnGroupSelected(object? sender, SelectionChangedEventArgs e)
    {
        VersionList.Items.Clear();
        _selected = null;
        InstallButton.IsEnabled = false;
        SelectedId.Text = "选择一个版本";
        SelectedMeta.Text = string.Empty;
        LoaderCombo.Items.Clear();
        LoaderVersionCombo.Items.Clear();
        InstallLoaderButton.IsEnabled = false;

        if (GroupList.SelectedItem is not ListBoxItem { Tag: List<ManifestEntry> items })
        {
            return;
        }

        var installed = _session.Services.Games.Installed
            .Select(v => v.Id)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var entry in items)
        {
            var isInstalled = installed.Contains(entry.Id);
            var row = BuildVersionRow(entry, isInstalled);
            VersionList.Items.Add(new ListBoxItem { Tag = entry, Content = row });
        }
    }

    private static Grid BuildVersionRow(ManifestEntry entry, bool isInstalled)
    {
        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        row.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(1, GridUnitType.Star)));

        var icon = VersionIcons.Load(VersionIcons.NameFor(entry.Type));
        if (icon is not null)
        {
            var image = new Image
            {
                Source = icon,
                Width = 26,
                Height = 26,
                Margin = new Thickness(0, 2, 8, 2),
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
                    Text = entry.DisplayName + (isInstalled ? "  ✓ 已安装" : string.Empty),
                    FontSize = 13,
                    Foreground = new SolidColorBrush(Color.Parse(isInstalled ? "#67D96B" : "#EDF3EA")),
                },
                new TextBlock
                {
                    Text = entry.Type + " · " + entry.ReleaseTime,
                    FontSize = 11,
                    Foreground = new SolidColorBrush(Color.Parse("#7C8A7A")),
                },
            },
        };
        Grid.SetColumn(text, 1);
        row.Children.Add(text);
        return row;
    }

    private void OnVersionSelected(object? sender, SelectionChangedEventArgs e)
    {
        _selected = (VersionList.SelectedItem as ListBoxItem)?.Tag as ManifestEntry;
        if (_selected is null)
        {
            SelectedId.Text = "选择一个版本";
            SelectedMeta.Text = string.Empty;
            InstallButton.IsEnabled = false;
            return;
        }

        SelectedId.Text = _selected.DisplayName;
        SelectedMeta.Text = $"{_selected.Type} · 发布于 {_selected.ReleaseTime}";
        InstallButton.IsEnabled = !_busy;
        _ = LoadCatalogAsync(_selected.Id);
    }

    private async Task LoadCatalogAsync(string mcVersion)
    {
        LoaderCombo.Items.Clear();
        LoaderVersionCombo.Items.Clear();
        InstallLoaderButton.IsEnabled = false;
        LoaderHint.IsVisible = true;
        LoaderHint.Text = "正在获取加载器列表…";

        try
        {
            var rows = await _session.Services.Loaders.CatalogAsync(mcVersion);
            var usable = rows.Where(r => r.State == LoaderState.Ok && r.Versions.Count > 0).ToList();
            foreach (var row in usable)
            {
                LoaderCombo.Items.Add(new ComboBoxItem { Tag = row, Content = row.Name });
            }

            if (usable.Count == 0)
            {
                LoaderHint.Text = "这个版本暂时没有可用的加载器列表（网络或接口问题）。";
                return;
            }

            LoaderHint.Text = "选好加载器和版本后点「安装加载器」，会和原版共存。";
            LoaderCombo.SelectedIndex = 0;
        }
        catch (Exception ex)
        {
            LoaderHint.Text = "加载器列表拉取失败：" + ex.Message;
        }
    }

    private void OnLoaderSelected(object? sender, SelectionChangedEventArgs e)
    {
        LoaderVersionCombo.Items.Clear();
        _loader = (LoaderCombo.SelectedItem as ComboBoxItem)?.Tag as LoaderRow;
        _loaderVersions = _loader?.Versions ?? Array.Empty<LoaderVersion>();
        if (_loader is null)
        {
            InstallLoaderButton.IsEnabled = false;
            return;
        }

        foreach (var version in _loaderVersions)
        {
            LoaderVersionCombo.Items.Add(version.Version + (version.Stable ? string.Empty : "（测试）"));
        }

        if (LoaderVersionCombo.Items.Count > 0)
        {
            LoaderVersionCombo.SelectedIndex = 0;
        }

        InstallLoaderButton.IsEnabled = !_busy;
    }

    private async void OnRefreshClick(object? sender, RoutedEventArgs e)
    {
        if (_busy)
        {
            return;
        }

        StatusLine.Text = "正在刷新清单…";
        try
        {
            var (grouped, info) = await _manifest.FetchGroupedAsync();
            if (grouped is null)
            {
                StatusLine.Text = "刷新失败：" + info.Error;
                return;
            }

            _grouped = grouped;
            FillGroups();
            StatusLine.Text = "清单已刷新。";
        }
        catch (Exception ex)
        {
            StatusLine.Text = "刷新失败：" + ex.Message;
        }
    }

    private async void OnInstallClick(object? sender, RoutedEventArgs e)
    {
        if (_busy || _selected is null)
        {
            return;
        }

        _busy = true;
        InstallButton.IsEnabled = false;
        InstallButton.Content = "正在安装…";
        ProgressText.Text = string.Empty;
        _setStatus($"安装 {_selected.DisplayName}…");

        try
        {
            var progress = new Progress<LaunchProgress>(p =>
                Dispatcher.UIThread.Post(() =>
                {
                    ProgressText.Text = p.Message;
                    _setStatus($"{p.Stage}：{p.Message}");
                }));

            var result = await _session.Services.Downloads.InstallVanillaAsync(
                _selected.Id, _session.Settings.MinecraftDir, progress);

            ProgressText.Text = result.Message;
            _setStatus(result.Message);

            if (result.Ok)
            {
                await _session.RefreshAsync();
                OnGroupSelected(null, null!);
                _ = LoadCatalogAsync(_selected.Id);
            }
        }
        catch (Exception ex)
        {
            ProgressText.Text = "安装失败：" + ex.Message;
            _setStatus("安装失败：" + ex.Message);
        }
        finally
        {
            _busy = false;
            InstallButton.Content = "安装这个版本";
            InstallButton.IsEnabled = _selected is not null;
        }
    }

    private async void OnInstallLoaderClick(object? sender, RoutedEventArgs e)
    {
        if (_busy || _selected is null || _loader is null)
        {
            return;
        }

        var index = LoaderVersionCombo.SelectedIndex;
        if (index < 0 || index >= _loaderVersions.Count)
        {
            return;
        }

        var loaderVersion = _loaderVersions[index];
        _busy = true;
        InstallLoaderButton.IsEnabled = false;
        InstallButton.IsEnabled = false;
        InstallLoaderButton.Content = "正在安装…";
        ProgressText.Text = string.Empty;
        _setStatus($"安装加载器 {_loader.Name} {loaderVersion.Version}…");

        try
        {
            var progress = new Progress<LaunchProgress>(p =>
                Dispatcher.UIThread.Post(() =>
                {
                    ProgressText.Text = p.Message;
                    _setStatus($"{p.Stage}：{p.Message}");
                }));

            var request = new LoaderInstallRequest(
                MinecraftVersion: _selected.Id,
                LoaderKey: _loader.Key,
                LoaderVersion: loaderVersion.Version,
                MinecraftDir: _session.Settings.MinecraftDir,
                InstallFabricApi: string.Equals(_loader.Key, "fabric", StringComparison.OrdinalIgnoreCase),
                OptifineType: loaderVersion.Type,
                OptifinePatch: loaderVersion.Patch);

            var result = await _session.Services.Loaders.InstallAsync(request, progress);
            ProgressText.Text = result.Message;
            _setStatus(result.Message);

            if (result.Ok)
            {
                await _session.RefreshAsync();
            }
        }
        catch (Exception ex)
        {
            ProgressText.Text = "安装加载器失败：" + ex.Message;
            _setStatus("安装加载器失败：" + ex.Message);
        }
        finally
        {
            _busy = false;
            InstallLoaderButton.Content = "安装加载器";
            InstallLoaderButton.IsEnabled = _loader is not null;
            InstallButton.IsEnabled = _selected is not null;
        }
    }
}
