using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Mosslight.Core.Services;
using Mosslight.Core.Services.Engine;

namespace Mosslight.Desktop.Views;

public partial class InstallOptionsView : UserControl
{
    private static readonly IBrush TextBright = new SolidColorBrush(Color.Parse("#EDF3EA"));
    private static readonly IBrush TextDim = new SolidColorBrush(Color.Parse("#7C8A7A"));
    private static readonly IBrush CardBg = new SolidColorBrush(Color.Parse("#151A16"));
    private static readonly IBrush CardBorder = new SolidColorBrush(Color.Parse("#22301F"));

    private readonly Session _session;
    private readonly ManifestEntry _entry;
    private readonly Action _back;
    private readonly Action<string> _setStatus;
    private readonly List<ListBox> _versionLists = new();
    private LoaderRow? _loader;
    private LoaderVersion? _loaderVersion;
    private bool _busy;

    public InstallOptionsView(Session session, ManifestEntry entry, Action back, Action<string> setStatus)
    {
        _session = session;
        _entry = entry;
        _back = back;
        _setStatus = setStatus;
        InitializeComponent();

        TitleText.Text = entry.DisplayName;
        NameBox.Text = entry.Id;
        TargetText.Text = $"这个文件夹名会用 `versions/` 下的目录名。安装到：{session.Settings.MinecraftDir}";
        _ = LoadCatalogAsync();
    }

    private async Task LoadCatalogAsync()
    {
        LoaderHost.Children.Clear();
        LoaderHost.Children.Add(new TextBlock
        {
            Text = "正在获取加载器列表…",
            Foreground = TextDim,
            FontSize = 12,
        });

        try
        {
            var rows = await _session.Services.Loaders.CatalogAsync(_entry.Id);
            LoaderHost.Children.Clear();
            var usable = rows.Where(r => r.State == LoaderState.Ok && r.Versions.Count > 0).ToList();
            foreach (var row in usable)
            {
                LoaderHost.Children.Add(BuildLoaderCard(row));
            }

            if (usable.Count == 0)
            {
                LoaderHost.Children.Add(new TextBlock
                {
                    Text = "这个版本暂时拿不到加载器列表（网络或接口问题）；也可以只装原版。",
                    Foreground = TextDim,
                    FontSize = 12,
                    TextWrapping = TextWrapping.Wrap,
                });
            }
        }
        catch (Exception ex)
        {
            LoaderHost.Children.Clear();
            LoaderHost.Children.Add(new TextBlock
            {
                Text = "加载器列表拉取失败：" + ex.Message,
                Foreground = TextDim,
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
            });
        }
    }

    private Border BuildLoaderCard(LoaderRow row)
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
            RenderTransform = new RotateTransform(0),
        };

        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
        var chevronHost = new Viewbox { Width = 12, Height = 12, Child = chevron, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(chevronHost, 0);
        header.Children.Add(chevronHost);

        var title = new TextBlock
        {
            Text = row.Name,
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
            Text = row.Count > 0 ? $"共 {row.Count} 个版本" : "没有可用版本",
            FontSize = 12,
            Foreground = TextDim,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(count, 2);
        header.Children.Add(count);

        var headerBorder = new Border
        {
            Background = Brushes.Transparent,
            Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand),
            Padding = new Thickness(14, 11, 14, 11),
            Child = header,
        };

        var list = new ListBox
        {
            Height = 150,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Margin = new Thickness(8, 0, 8, 8),
        };
        var body = new StackPanel { IsVisible = false, Children = { list } };
        foreach (var version in row.Versions)
        {
            list.Items.Add(version.Version + (version.Stable ? string.Empty : "（测试）"));
        }

        list.SelectionChanged += (_, _) =>
        {
            if (list.SelectedIndex < 0)
            {
                return;
            }

            foreach (var other in _versionLists)
            {
                if (!ReferenceEquals(other, list))
                {
                    other.SelectedIndex = -1;
                }
            }

            _loader = row;
            _loaderVersion = row.Versions[list.SelectedIndex];
            UpdateSummary();
        };
        _versionLists.Add(list);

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

    private void UpdateSummary()
    {
        Summary.Text = _loader is null
            ? "不选加载器：只装原版。"
            : $"将安装 {_loader.Name} {_loaderVersion?.Version}（原版 {_entry.Id} 会一起装）。";
    }

    private async void OnStartClick(object? sender, RoutedEventArgs e)
    {
        if (_busy)
        {
            return;
        }

        _busy = true;
        StartButton.IsEnabled = false;
        StartButton.Content = "正在下载…";
        _setStatus($"安装 {_entry.DisplayName}…");

        try
        {
            var progress = new Progress<LaunchProgress>(p =>
                Dispatcher.UIThread.Post(() =>
                {
                    Summary.Text = p.Message;
                    _setStatus($"{p.Stage}：{p.Message}");
                }));

            var mcDir = _session.Settings.MinecraftDir;
            var notes = new List<string>();
            var vanilla = await _session.Services.Downloads.InstallVanillaAsync(
                _entry.Id, mcDir, progress);

            if (!vanilla.Ok)
            {
                Summary.Text = "原版安装失败：" + vanilla.Message;
                return;
            }

            if (vanilla.FilesFailed > 0)
            {
                var failed = string.Join("、", (vanilla.FailedFiles ?? Array.Empty<string>()).Take(3));
                notes.Add($"原版有 {vanilla.FilesFailed} 个文件没下成功（{failed}…）");
            }

            if (_loader is not null && _loaderVersion is not null)
            {
                var request = new LoaderInstallRequest(
                    MinecraftVersion: _entry.Id,
                    LoaderKey: _loader.Key,
                    LoaderVersion: _loaderVersion.Version,
                    MinecraftDir: mcDir,
                    InstallFabricApi: string.Equals(_loader.Key, "fabric", StringComparison.OrdinalIgnoreCase),
                    OptifineType: _loaderVersion.Type,
                    OptifinePatch: _loaderVersion.Patch);

                var loaderResult = await _session.Services.Loaders.InstallAsync(request, progress);
                if (loaderResult.Download is { FilesFailed: > 0 } download)
                {
                    notes.Add($"加载器有 {download.FilesFailed} 个文件没下成功");
                }

                Summary.Text = loaderResult.Message
                               + (notes.Count > 0 ? "　⚠ " + string.Join("；", notes) : string.Empty);
                _setStatus(loaderResult.Message);
            }
            else
            {
                Summary.Text = vanilla.Message
                               + (notes.Count > 0 ? "　⚠ " + string.Join("；", notes) : string.Empty);
                _setStatus(vanilla.Message);
            }

            await _session.RefreshAsync();
        }
        catch (Exception ex)
        {
            Summary.Text = "安装失败：" + ex.Message;
            _setStatus("安装失败：" + ex.Message);
        }
        finally
        {
            _busy = false;
            StartButton.IsEnabled = true;
            StartButton.Content = "开始下载";
        }
    }

    private void OnBackClick(object? sender, RoutedEventArgs e) => _back();
}
