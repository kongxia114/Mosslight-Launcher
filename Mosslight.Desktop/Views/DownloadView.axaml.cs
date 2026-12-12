using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Mosslight.Core.Services;
using Mosslight.Core.Services.Engine;
using Mosslight.Core.Settings;

namespace Mosslight.Desktop.Views;

public partial class DownloadView : UserControl
{
    private static readonly IBrush TextBright = new SolidColorBrush(Color.Parse("#EDF3EA"));
    private static readonly IBrush TextDim = new SolidColorBrush(Color.Parse("#7C8A7A"));
    private static readonly IBrush CardBg = new SolidColorBrush(Color.Parse("#151A16"));
    private static readonly IBrush CardBorder = new SolidColorBrush(Color.Parse("#22301F"));

    private readonly Session _session;
    private readonly Action<ManifestEntry> _openInstall;
    private readonly Action<string> _setStatus;
    private readonly VersionManifest _manifest;
    private GroupedVersions? _grouped;

    public DownloadView(Session session, Action<ManifestEntry> openInstall, Action<string> setStatus)
    {
        _session = session;
        _openInstall = openInstall;
        _setStatus = setStatus;
        _manifest = new VersionManifest(AppSettings.ResolveConfigDir(AppContext.BaseDirectory));
        InitializeComponent();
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
            Build();
            StatusLine.Text = info.Stale ? "清单来自缓存（可能不是最新的）。" : "清单已更新。";
        }
        catch (Exception ex)
        {
            StatusLine.Text = "获取清单失败：" + ex.Message;
        }
    }

    private void Build()
    {
        GroupHost.Children.Clear();
        if (_grouped is null)
        {
            return;
        }

        var latest = new Border
        {
            CornerRadius = new CornerRadius(10),
            Background = CardBg,
            BorderBrush = CardBorder,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(16, 12, 16, 12),
            Child = new StackPanel
            {
                Spacing = 8,
                Children =
                {
                    new TextBlock
                    {
                        Text = "最新版本",
                        FontSize = 15,
                        FontWeight = FontWeight.Bold,
                        Foreground = TextBright,
                    },
                },
            },
        };
        var latestStack = (StackPanel)((Border)latest).Child!;

        if (_grouped.LatestRelease is { } release)
        {
            latestStack.Children.Add(BuildEntryButton(release, "最新正式版"));
        }

        if (_grouped.LatestSnapshot is { } snapshot)
        {
            latestStack.Children.Add(BuildEntryButton(snapshot, "最新预览版"));
        }

        GroupHost.Children.Add(latest);

        foreach (var (name, items) in _grouped.Groups)
        {
            GroupHost.Children.Add(BuildGroupCard(name, items));
        }
    }

    private Border BuildGroupCard(string name, List<ManifestEntry> items)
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
            Text = name,
            FontSize = 15,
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
            Padding = new Thickness(16, 12, 16, 12),
            Child = header,
        };

        var body = new StackPanel { Spacing = 2, Margin = new Thickness(8, 0, 8, 8) };
        var built = false;

        void Toggle()
        {
            if (!built)
            {
                foreach (var entry in items)
                {
                    body.Children.Add(BuildEntryButton(entry, entry.DisplayName, entry.Type));
                }

                built = true;
            }

            var open = body.IsVisible == false;
            body.IsVisible = open;
            ((RotateTransform)chevron.RenderTransform!).Angle = open ? 90 : 0;
        }

        body.IsVisible = false;
        headerBorder.PointerPressed += (_, _) => Toggle();

        return new Border
        {
            CornerRadius = new CornerRadius(10),
            Background = CardBg,
            BorderBrush = CardBorder,
            BorderThickness = new Thickness(1),
            Child = new StackPanel { Children = { headerBorder, body } },
        };
    }

    private Button BuildEntryButton(ManifestEntry entry, string label, string? type = null)
    {
        var icon = VersionIcons.Load(VersionIcons.NameFor(type ?? entry.Type));
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };

        if (icon is not null)
        {
            var image = new Image
            {
                Source = icon,
                Width = 28,
                Height = 28,
                Margin = new Thickness(0, 0, 10, 0),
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
                    Text = label,
                    FontSize = 14,
                    FontWeight = FontWeight.SemiBold,
                    Foreground = TextBright,
                },
                new TextBlock
                {
                    Text = entry.Type + " · " + entry.ReleaseTime,
                    FontSize = 11,
                    Foreground = TextDim,
                },
            },
        };
        Grid.SetColumn(text, icon is null ? 0 : 1);
        row.Children.Add(text);

        var arrow = new TextBlock
        {
            Text = "选择 ›",
            FontSize = 12,
            Foreground = TextDim,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(arrow, 2);
        row.Children.Add(arrow);

        var button = new Button
        {
            Content = row,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(10, 8, 10, 8),
        };
        button.Click += (_, _) => _openInstall(entry);
        return button;
    }

    private async void OnRefreshClick(object? sender, RoutedEventArgs e)
    {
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
            Build();
            StatusLine.Text = "清单已刷新。";
        }
        catch (Exception ex)
        {
            StatusLine.Text = "刷新失败：" + ex.Message;
        }
    }
}
