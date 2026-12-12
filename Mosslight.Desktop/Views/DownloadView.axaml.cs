using Avalonia.Controls;
using Avalonia.Interactivity;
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
            VersionList.Items.Add(new ListBoxItem
            {
                Tag = entry,
                Content = new StackPanel
                {
                    Children =
                    {
                        new TextBlock
                        {
                            Text = entry.DisplayName + (isInstalled ? "  ✓ 已安装" : string.Empty),
                            FontSize = 13,
                            Foreground = new SolidColorBrush(Color.Parse(
                                isInstalled ? "#67D96B" : "#EDF3EA")),
                        },
                        new TextBlock
                        {
                            Text = entry.Type + " · " + entry.ReleaseTime,
                            FontSize = 11,
                            Foreground = new SolidColorBrush(Color.Parse("#7C8A7A")),
                        },
                    },
                },
            });
        }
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
        SelectedMeta.Text = $"{_selected.Type} · 发布于 {_selected.ReleaseTime}\n{_selected.Url}";
        InstallButton.IsEnabled = !_busy;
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
}
