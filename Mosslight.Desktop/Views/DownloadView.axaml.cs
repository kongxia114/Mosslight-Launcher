using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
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
    private readonly Action _openVersions;
    private string _currentKey = "mc";

    public DownloadView(Session session, Action<ManifestEntry> openInstall, Action<string> setStatus,
        string initialKey = "mc", Action? openVersions = null)
    {
        _session = session;
        _openInstall = openInstall;
        _setStatus = setStatus;
        _openVersions = openVersions ?? (() => { });
        _manifest = new VersionManifest(AppSettings.ResolveConfigDir(AppContext.BaseDirectory));
        InitializeComponent();
        BuildCategories();
        Select(initialKey);
    }

    private void BuildCategories()
    {
        AddCategory("版本");
        AddItem("Minecraft", "mc", "Icon.Boxes");
        AddCategory("社区资源");
        AddItem("模组", "mods", "Icon.Boxes");
        AddItem("整合包", "modpacks", "Icon.Download");
        AddItem("数据包", "datapacks", "Icon.Egg");
        AddItem("资源包", "resourcepacks", "Icon.Palette");
        AddItem("光影包", "shaders", "Icon.Palette");
        AddItem("世界", "worlds", "Icon.Globe");
        AddItem("收藏夹", "favorites", "Icon.Heart");
        AddCategory("安装包");
        AddItem("Minecraft", "installer-mc", "Icon.Download");
        AddItem("Forge", "installer-forge", "Icon.Settings");
        AddItem("NeoForge", "installer-neoforge", "Icon.Settings");
        AddItem("Cleanroom", "installer-cleanroom", "Icon.Power");
        AddItem("Fabric", "installer-fabric", "Icon.Egg");
        AddItem("Legacy Fabric", "installer-legacyfabric", "Icon.Egg");
        AddItem("Quilt", "installer-quilt", "Icon.Egg");
        AddItem("OptiFine", "installer-optifine", "Icon.Palette");
    }

    private void AddCategory(string title)
    {
        CategoryHost.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 12,
            Foreground = new SolidColorBrush(Color.Parse("#6E7C6C")),
            Margin = new Thickness(10, 10, 0, 4),
        });
    }

    private void AddItem(string title, string key, string iconKey)
    {
        var path = new Avalonia.Controls.Shapes.Path
        {
            Data = Application.Current!.FindResource(iconKey) as Geometry ?? Geometry.Parse("M4,4 L20,20"),
            Stroke = new SolidColorBrush(Color.Parse("#9FB39C")),
            StrokeThickness = 2,
            StrokeJoin = PenLineJoin.Round,
            StrokeLineCap = PenLineCap.Round,
            Width = 15,
            Height = 15,
            Stretch = Stretch.Uniform,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var button = new Button
        {
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 9,
                Children =
                {
                    path,
                    new TextBlock
                    {
                        Text = title,
                        FontSize = 13,
                        Foreground = new SolidColorBrush(Color.Parse("#C9D6C4")),
                        VerticalAlignment = VerticalAlignment.Center,
                    },
                },
            },
            Tag = key,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Padding = new Thickness(10, 8, 10, 8),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
        };
        button.Click += (_, _) => Select(key);
        CategoryHost.Children.Add(button);
    }

    private void Select(string key)
    {
        _currentKey = key;
        foreach (var child in CategoryHost.Children)
        {
            if (child is Button button)
            {
                button.Background = (string?)button.Tag == key
                    ? new SolidColorBrush(Color.Parse("#1F2C21"))
                    : Brushes.Transparent;
            }
        }

        ContentHost.Content = key switch
        {
            "mc" or "installer-mc" => BuildManifestPanel(),
            "mods" => BuildModrinthPanel("模组", "mod"),
            "resourcepacks" => BuildModrinthPanel("资源包", "resourcepack"),
            "shaders" => BuildModrinthPanel("光影包", "shader"),
            "modpacks" => Stack(BuildModpackPanel(), BuildModpackOnlineSection()),
            "datapacks" => BuildDatapacksPanel(),
            "worlds" => BuildWorldsPanel(),
            "favorites" => BuildFavoritesPanel(),
            _ => Placeholder("安装包", "这家加载器的独立安装页还没做。请走「版本 → Minecraft」选好版本后，在安装选项里选加载器。"),
        };
    }

    private static Control Placeholder(string title, string text)
        => new Border
        {
            CornerRadius = new CornerRadius(10),
            Background = CardBg,
            BorderBrush = CardBorder,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(20),
            Child = new StackPanel
            {
                Spacing = 8,
                Children =
                {
                    new TextBlock { Text = title, FontSize = 20, FontWeight = FontWeight.Bold, Foreground = TextBright },
                    new TextBlock { Text = text, FontSize = 12, Foreground = TextDim, TextWrapping = TextWrapping.Wrap },
                },
            },
        };

    private static Border Card(Control child)
        => new()
        {
            CornerRadius = new CornerRadius(10),
            Background = CardBg,
            BorderBrush = CardBorder,
            BorderThickness = new Thickness(1),
            Child = child,
        };

    private Control BuildManifestPanel()
    {
        var host = new StackPanel { Spacing = 10 };
        var root = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto") };

        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        var countText = new TextBlock
        {
            Text = "正在获取版本清单…",
            FontSize = 12,
            Foreground = TextDim,
            VerticalAlignment = VerticalAlignment.Center,
        };
        header.Children.Add(countText);
        var refresh = new Button { Content = "刷新清单", Padding = new Thickness(14, 6) };
        Grid.SetColumn(refresh, 1);
        header.Children.Add(refresh);
        root.Children.Add(header);

        var scroll = new ScrollViewer { Content = host, Margin = new Thickness(0, 10, 0, 0) };
        Grid.SetRow(scroll, 1);
        root.Children.Add(scroll);

        refresh.Click += (_, _) => _ = LoadManifestAsync(host, countText);

        if (_grouped is not null)
        {
            RenderManifest(host, countText, _grouped);
        }
        else
        {
            _ = LoadManifestAsync(host, countText);
        }

        return root;
    }

    private async Task LoadManifestAsync(StackPanel host, TextBlock countText)
    {
        countText.Text = "正在获取版本清单…";
        try
        {
            var (grouped, info) = await _manifest.FetchGroupedAsync();
            if (grouped is null)
            {
                countText.Text = "获取不到清单：" + info.Error;
                return;
            }

            _grouped = grouped;
            RenderManifest(host, countText, grouped);
        }
        catch (Exception ex)
        {
            countText.Text = "获取清单失败：" + ex.Message;
        }
    }

    private void RenderManifest(StackPanel host, TextBlock countText, GroupedVersions grouped)
    {
        host.Children.Clear();
        var total = grouped.Groups.Sum(g => g.Items.Count);
        countText.Text = $"共 {total} 个版本";

        var latest = Card(new StackPanel
        {
            Spacing = 8,
            Margin = new Thickness(4),
            Children =
            {
                new TextBlock
                {
                    Text = "最新版本",
                    FontSize = 15,
                    FontWeight = FontWeight.Bold,
                    Foreground = TextBright,
                    Margin = new Thickness(12, 8, 0, 0),
                },
            },
        });
        var latestStack = (StackPanel)((Border)latest).Child!;
        if (grouped.LatestRelease is { } release)
        {
            latestStack.Children.Add(BuildEntryButton(release, "最新正式版"));
        }

        if (grouped.LatestSnapshot is { } snapshot)
        {
            latestStack.Children.Add(BuildEntryButton(snapshot, "最新预览版"));
        }

        host.Children.Add(latest);

        foreach (var (name, items) in grouped.Groups)
        {
            host.Children.Add(BuildGroupCard(name, items));
        }
    }

    private Border BuildGroupCard(string name, List<ManifestEntry> items)
    {
        var chevron = MakeChevron();
        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
        var chevronHost = new Viewbox
        {
            Width = 12,
            Height = 12,
            Child = chevron,
            VerticalAlignment = VerticalAlignment.Center,
        };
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

        var body = new StackPanel { Spacing = 2, Margin = new Thickness(8, 0, 8, 8), IsVisible = false };
        var built = false;
        headerBorder.PointerPressed += (_, _) =>
        {
            if (!built)
            {
                foreach (var entry in items)
                {
                    body.Children.Add(BuildEntryButton(entry, entry.DisplayName, entry.Type));
                }

                built = true;
            }

            body.IsVisible = !body.IsVisible;
            ((RotateTransform)chevron.RenderTransform!).Angle = body.IsVisible ? 90 : 0;
        };

        return Card(new StackPanel { Children = { headerBorder, body } });
    }

    private static Avalonia.Controls.Shapes.Path MakeChevron()
        => new()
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
                new TextBlock { Text = label, FontSize = 14, FontWeight = FontWeight.SemiBold, Foreground = TextBright },
                new TextBlock { Text = entry.Type + " · " + entry.ReleaseTime, FontSize = 11, Foreground = TextDim },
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

    private Control BuildFavoritesPanel()
    {
        var root = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto") };
        var list = new ListBox { Background = Brushes.Transparent, BorderThickness = new Thickness(0) };
        var card = Card(list);
        card.Margin = new Thickness(0, 0, 0, 10);
        root.Children.Add(card);

        var info = new TextBlock
        {
            Text = "",
            FontSize = 12,
            Foreground = TextDim,
            TextWrapping = TextWrapping.Wrap,
        };
        Grid.SetRow(info, 1);
        root.Children.Add(info);

        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        var openVersions = new Button { Content = "去版本管理", Padding = new Thickness(16, 8) };
        actions.Children.Add(openVersions);
        Grid.SetRow(actions, 2);
        root.Children.Add(actions);

        void Reload()
        {
            list.Items.Clear();
            var paths = _session.Settings.FavoriteVersionPaths;
            foreach (var path in paths)
            {
                list.Items.Add(new ListBoxItem
                {
                    Content = new StackPanel
                    {
                        Children =
                        {
                            new TextBlock { Text = Path.GetFileName(path), FontSize = 13, Foreground = TextBright },
                            new TextBlock { Text = path, FontSize = 11, Foreground = TextDim },
                        },
                    },
                });
            }

            info.Text = paths.Count == 0
                ? "还没有收藏的版本：在「版本管理」里选中版本点「☆ 收藏」。"
                : $"共 {paths.Count} 个收藏版本。";
        }

        openVersions.Click += (_, _) => _openVersions();
        Reload();
        return root;
    }

    private Control BuildWorldsPanel()
    {
        var root = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto") };
        var savesDir = Path.Combine(_session.Settings.MinecraftDir, "saves");

        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        var count = new TextBlock { Text = "", FontSize = 12, Foreground = TextDim, VerticalAlignment = VerticalAlignment.Center };
        header.Children.Add(count);
        var open = new Button { Content = "打开存档文件夹", Padding = new Thickness(14, 6) };
        Grid.SetColumn(open, 1);
        header.Children.Add(open);
        root.Children.Add(header);

        var list = new ListBox { Background = Brushes.Transparent, BorderThickness = new Thickness(0) };
        var card = Card(list);
        card.Margin = new Thickness(0, 10, 0, 0);
        Grid.SetRow(card, 1);
        root.Children.Add(card);

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            Margin = new Thickness(0, 10, 0, 0),
        };
        var backup = new Button { Content = "备份选中存档（zip）", IsEnabled = false, Padding = new Thickness(16, 8) };
        var openSelected = new Button { Content = "打开存档文件夹", IsEnabled = false, Padding = new Thickness(16, 8) };
        actions.Children.Add(backup);
        actions.Children.Add(openSelected);
        Grid.SetRow(actions, 2);
        root.Children.Add(actions);

        string? selected = null;

        void Reload()
        {
            list.Items.Clear();
            if (!Directory.Exists(savesDir))
            {
                count.Text = "还没有存档（saves 目录不存在）。";
                return;
            }

            var worlds = Directory.GetDirectories(savesDir)
                .OrderByDescending(d => Directory.GetLastWriteTime(d))
                .ToList();
            foreach (var dir in worlds)
            {
                var name = Path.GetFileName(dir);
                var size = 0L;
                try
                {
                    size = new DirectoryInfo(dir).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length);
                }
                catch (Exception)
                {
                }

                list.Items.Add(new ListBoxItem
                {
                    Tag = dir,
                    Content = new StackPanel
                    {
                        Children =
                        {
                            new TextBlock { Text = name, FontSize = 13, Foreground = TextBright },
                            new TextBlock
                            {
                                Text = $"{Math.Round(size / 1024.0 / 1024.0, 1)} MB · " +
                                       Directory.GetLastWriteTime(dir).ToString("yyyy-MM-dd HH:mm"),
                                FontSize = 11,
                                Foreground = TextDim,
                            },
                        },
                    },
                });
            }

            count.Text = $"共 {worlds.Count} 个存档";
            backup.IsEnabled = false;
            openSelected.IsEnabled = false;
        }

        open.Click += (_, _) =>
        {
            try
            {
                Directory.CreateDirectory(savesDir);
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = savesDir,
                    UseShellExecute = true,
                });
            }
            catch (Exception ex)
            {
                count.Text = "打不开目录：" + ex.Message;
            }
        };

        list.SelectionChanged += (_, _) =>
        {
            selected = (list.SelectedItem as ListBoxItem)?.Tag as string;
            backup.IsEnabled = selected is not null;
            openSelected.IsEnabled = selected is not null;
        };

        openSelected.Click += (_, _) =>
        {
            if (selected is null)
            {
                return;
            }

            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = selected,
                UseShellExecute = true,
            });
        };

        backup.Click += (_, _) =>
        {
            if (selected is null)
            {
                return;
            }

            try
            {
                var name = Path.GetFileName(selected);
                var target = Path.Combine(
                    _session.Settings.MinecraftDir,
                    "Mosslight-backups",
                    $"{name}-{DateTime.Now:yyyyMMdd-HHmmss}.zip");
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                System.IO.Compression.ZipFile.CreateFromDirectory(selected, target);
                count.Text = "已备份到 " + target;
                _setStatus("存档已备份：" + target);
            }
            catch (Exception ex)
            {
                count.Text = "备份失败：" + ex.Message;
            }
        };

        Reload();
        return root;
    }

    private static Control Stack(params Control[] children)
    {
        var panel = new StackPanel { Spacing = 14 };
        foreach (var child in children)
        {
            panel.Children.Add(child);
        }

        return panel;
    }

    private Control BuildModpackOnlineSection()
    {
        var root = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,*,Auto") };

        root.Children.Add(new TextBlock
        {
            Text = "从 Modrinth 装整合包",
            FontSize = 16,
            FontWeight = FontWeight.Bold,
            Foreground = TextBright,
        });

        var searchRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 8, 0, 0) };
        var query = new TextBox { Watermark = "搜索整合包…" };
        searchRow.Children.Add(query);
        var search = new Button { Content = "搜索", Padding = new Thickness(16, 6), Margin = new Thickness(8, 0, 0, 0) };
        Grid.SetColumn(search, 1);
        searchRow.Children.Add(search);
        Grid.SetRow(searchRow, 1);
        root.Children.Add(searchRow);

        var results = new ListBox { Background = Brushes.Transparent, BorderThickness = new Thickness(0) };
        var card = Card(results);
        card.Margin = new Thickness(0, 8, 0, 0);
        Grid.SetRow(card, 2);
        root.Children.Add(card);

        var footer = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 10, 0, 0) };
        var status = new TextBlock
        {
            Text = "",
            FontSize = 12,
            Foreground = TextDim,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
        };
        footer.Children.Add(status);
        var install = new Button
        {
            Content = "安装选中整合包",
            Padding = new Thickness(18, 8),
            IsEnabled = false,
            Background = AccentTheme.Accent,
            Foreground = Brushes.White,
        };
        Grid.SetColumn(install, 1);
        footer.Children.Add(install);
        Grid.SetRow(footer, 3);
        root.Children.Add(footer);

        string? selectedId = null;
        string selectedName = string.Empty;

        async Task SearchAsync()
        {
            status.Text = "搜索中…";
            results.Items.Clear();
            install.IsEnabled = false;
            try
            {
                var response = await _session.Services.Mods.SearchAsync(
                    query: query.Text ?? string.Empty,
                    projectType: "modpack",
                    limit: 20);
                var hits = response["hits"] as JsonArray ?? new JsonArray();
                foreach (var node in hits)
                {
                    if (node is not JsonObject hit)
                    {
                        continue;
                    }

                    var id = hit["project_id"]?.GetValue<string>() ?? string.Empty;
                    var name = hit["title"]?.GetValue<string>() ?? id;
                    var description = hit["description"]?.GetValue<string>() ?? string.Empty;
                    if (id.Length == 0)
                    {
                        continue;
                    }

                    results.Items.Add(new ListBoxItem
                    {
                        Tag = id,
                        Content = new StackPanel
                        {
                            Children =
                            {
                                new TextBlock { Text = name, FontSize = 13, Foreground = TextBright },
                                new TextBlock
                                {
                                    Text = description,
                                    FontSize = 11,
                                    Foreground = TextDim,
                                    TextWrapping = TextWrapping.Wrap,
                                },
                            },
                        },
                    });
                }

                status.Text = $"找到 {results.Items.Count} 个整合包。";
            }
            catch (Exception ex)
            {
                status.Text = "搜索失败：" + ex.Message;
            }
        }

        search.Click += (_, _) => _ = SearchAsync();
        query.KeyDown += (_, e) =>
        {
            if (e.Key == Avalonia.Input.Key.Enter)
            {
                _ = SearchAsync();
            }
        };

        results.SelectionChanged += (_, _) =>
        {
            selectedId = (results.SelectedItem as ListBoxItem)?.Tag as string;
            selectedName = (results.SelectedItem as ListBoxItem)?.Content is StackPanel sp
                           && sp.Children.FirstOrDefault() is TextBlock tb
                ? tb.Text ?? string.Empty
                : string.Empty;
            install.IsEnabled = selectedId is not null;
        };

        install.Click += async (_, _) =>
        {
            if (selectedId is null)
            {
                return;
            }

            install.IsEnabled = false;
            status.Text = $"正在获取「{selectedName}」的下载地址…";
            try
            {
                var versions = await _session.Services.Mods.ProjectVersionsAsync(selectedId);
                string? url = null;
                foreach (var version in versions)
                {
                    if (version["files"] is not JsonArray files)
                    {
                        continue;
                    }

                    foreach (var file in files.OfType<JsonObject>())
                    {
                        var name = file["filename"]?.GetValue<string>() ?? string.Empty;
                        var fileUrl = file["url"]?.GetValue<string>() ?? string.Empty;
                        if (name.EndsWith(".mrpack", StringComparison.OrdinalIgnoreCase)
                            && fileUrl.Length > 0)
                        {
                            url = fileUrl;
                            break;
                        }
                    }

                    if (url is not null)
                    {
                        break;
                    }
                }

                if (url is null)
                {
                    status.Text = "这个整合包没有 .mrpack 文件，暂时装不了。";
                    return;
                }

                status.Text = "正在下载整合包…";
                using var http = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromMinutes(10) };
                var bytes = await http.GetByteArrayAsync(url);
                var temp = Path.Combine(Path.GetTempPath(), $"{selectedId}-{Guid.NewGuid():N}.mrpack");
                await File.WriteAllBytesAsync(temp, bytes);

                var progress = new Progress<LaunchProgress>(p =>
                    Dispatcher.UIThread.Post(() => status.Text = p.Message));
                var result = await _session.Services.Modpacks.InstallAsync(
                    new ModpackInstallRequest(temp, _session.Settings.MinecraftDir),
                    progress);
                status.Text = result.Message;
                _setStatus(result.Message);
                await _session.RefreshAsync();
            }
            catch (Exception ex)
            {
                status.Text = "安装失败：" + ex.Message;
            }
            finally
            {
                install.IsEnabled = true;
            }
        };

        return root;
    }

    private Control BuildModpackPanel()
    {
        var root = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,*") };
        var panel = new StackPanel { Spacing = 10 };
        root.Children.Add(panel);

        panel.Children.Add(new TextBlock
        {
            Text = "整合包（.mrpack）",
            FontSize = 20,
            FontWeight = FontWeight.Bold,
            Foreground = TextBright,
        });
        panel.Children.Add(new TextBlock
        {
            Text = "选一个本地 .mrpack 文件，启动器会解析里面的 mod / 覆盖文件并装成一个独立版本。",
            FontSize = 12,
            Foreground = TextDim,
            TextWrapping = TextWrapping.Wrap,
        });

        var pickRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        var pathBox = new TextBox { Watermark = "还没选 .mrpack 文件" };
        pickRow.Children.Add(pathBox);
        var pick = new Button { Content = "选择文件…", Padding = new Thickness(14, 6), Margin = new Thickness(8, 0, 0, 0) };
        Grid.SetColumn(pick, 1);
        pickRow.Children.Add(pick);
        panel.Children.Add(pickRow);

        var nameBox = new TextBox { Watermark = "实例名（可选，默认用整合包名字）" };
        panel.Children.Add(nameBox);

        var status = new TextBlock
        {
            Text = "",
            FontSize = 12,
            Foreground = TextDim,
            TextWrapping = TextWrapping.Wrap,
        };
        panel.Children.Add(status);

        var install = new Button
        {
            Content = "安装整合包",
            HorizontalAlignment = HorizontalAlignment.Left,
            Padding = new Thickness(20, 9),
            Background = AccentTheme.Accent,
            Foreground = Brushes.White,
        };
        panel.Children.Add(install);

        pick.Click += async (_, _) =>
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
                FileTypeFilter = new[]
                {
                    new FilePickerFileType("Modrinth 整合包")
                    {
                        Patterns = new[] { "*.mrpack" },
                    },
                },
            });
            var file = files.FirstOrDefault()?.TryGetLocalPath();
            if (!string.IsNullOrWhiteSpace(file))
            {
                pathBox.Text = file;
            }
        };

        install.Click += async (_, _) =>
        {
            var path = (pathBox.Text ?? string.Empty).Trim();
            if (!File.Exists(path))
            {
                status.Text = "先选一个存在的 .mrpack 文件。";
                return;
            }

            install.IsEnabled = false;
            status.Text = "正在安装整合包…";
            try
            {
                var progress = new Progress<LaunchProgress>(p =>
                    Dispatcher.UIThread.Post(() => status.Text = p.Message));
                var result = await _session.Services.Modpacks.InstallAsync(
                    new ModpackInstallRequest(
                        path,
                        _session.Settings.MinecraftDir,
                        string.IsNullOrWhiteSpace(nameBox.Text) ? null : nameBox.Text!.Trim()),
                    progress);
                status.Text = result.Message + (result.NeedsLoader ? "（还缺加载器，启动前要先装）" : string.Empty);
                _setStatus(result.Message);
                await _session.RefreshAsync();
            }
            catch (Exception ex)
            {
                status.Text = "安装失败：" + ex.Message;
            }
            finally
            {
                install.IsEnabled = true;
            }
        };

        Grid.SetRow(panel, 0);
        return root;
    }

    private Control BuildDatapacksPanel()
    {
        var root = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,*,Auto") };
        var savesDir = Path.Combine(_session.Settings.MinecraftDir, "saves");
        var worlds = Directory.Exists(savesDir)
            ? Directory.GetDirectories(savesDir).OrderBy(d => d).ToList()
            : new List<string>();

        var picker = new ComboBox
        {
            ItemsSource = worlds.Select(Path.GetFileName).ToList(),
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        root.Children.Add(picker);

        var info = new TextBlock
        {
            Text = worlds.Count == 0 ? "没有存档：先创建一个世界。" : "选一个存档查看它的数据包。",
            FontSize = 12,
            Foreground = TextDim,
            Margin = new Thickness(0, 8, 0, 0),
            TextWrapping = TextWrapping.Wrap,
        };
        Grid.SetRow(info, 1);
        root.Children.Add(info);

        var list = new ListBox { Background = Brushes.Transparent, BorderThickness = new Thickness(0) };
        var card = Card(list);
        card.Margin = new Thickness(0, 8, 0, 0);
        Grid.SetRow(card, 2);
        root.Children.Add(card);

        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Margin = new Thickness(0, 10, 0, 0) };
        var open = new Button { Content = "打开数据包文件夹", Padding = new Thickness(16, 8) };
        var import = new Button { Content = "导入数据包 zip", Padding = new Thickness(16, 8) };
        actions.Children.Add(open);
        actions.Children.Add(import);
        Grid.SetRow(actions, 3);
        root.Children.Add(actions);

        string DatapackDir()
        {
            if (picker.SelectedIndex < 0 || picker.SelectedIndex >= worlds.Count)
            {
                return string.Empty;
            }

            return Path.Combine(worlds[picker.SelectedIndex], "datapacks");
        }

        void Reload()
        {
            list.Items.Clear();
            var dir = DatapackDir();
            if (dir.Length == 0)
            {
                return;
            }

            if (!Directory.Exists(dir))
            {
                info.Text = "这个存档还没有 datapacks 目录（进一次游戏会生成）。";
                return;
            }

            var packs = Directory.GetFileSystemEntries(dir)
                .OrderBy(p => p)
                .ToList();
            foreach (var path in packs)
            {
                list.Items.Add(new ListBoxItem
                {
                    Content = new TextBlock
                    {
                        Text = Path.GetFileName(path),
                        FontSize = 13,
                        Foreground = TextBright,
                    },
                });
            }

            info.Text = $"共 {packs.Count} 个数据包。";
        }

        picker.SelectionChanged += (_, _) => Reload();
        if (worlds.Count > 0)
        {
            picker.SelectedIndex = 0;
        }

        open.Click += (_, _) =>
        {
            var dir = DatapackDir();
            if (dir.Length == 0)
            {
                return;
            }

            Directory.CreateDirectory(dir);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = dir,
                UseShellExecute = true,
            });
        };

        import.Click += async (_, _) =>
        {
            var dir = DatapackDir();
            if (dir.Length == 0)
            {
                info.Text = "先选一个存档。";
                return;
            }

            var storage = TopLevel.GetTopLevel(this)?.StorageProvider;
            if (storage is null)
            {
                return;
            }

            var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "选择数据包",
                AllowMultiple = false,
                FileTypeFilter = new[] { new FilePickerFileType("数据包") { Patterns = new[] { "*.zip" } } },
            });
            var source = files.FirstOrDefault()?.TryGetLocalPath();
            if (string.IsNullOrWhiteSpace(source))
            {
                return;
            }

            Directory.CreateDirectory(dir);
            var target = Path.Combine(dir, Path.GetFileName(source));
            File.Copy(source, target, overwrite: true);
            info.Text = "已导入：" + Path.GetFileName(source);
            Reload();
        };

        Reload();
        return root;
    }

    private Control BuildModrinthPanel(string title, string projectType)
    {
        var host = new ContentControl();
        host.Content = BuildSearchPanel();
        return host;

        Control BuildSearchPanel()
        {
            var root = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,Auto,*,Auto") };

            var searchRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            var query = new TextBox { Watermark = $"在 Modrinth 搜索{title}…（留空看热门）" };
            searchRow.Children.Add(query);
            var search = new Button { Content = "搜索", Padding = new Thickness(16, 6), Margin = new Thickness(8, 0, 0, 0) };
            Grid.SetColumn(search, 1);
            searchRow.Children.Add(search);
            root.Children.Add(searchRow);

            var filterRow = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("Auto,Auto,*"),
                Margin = new Thickness(0, 8, 0, 0),
            };
            var versionFilter = new ComboBox { Width = 150 };
            versionFilter.Items.Add("全部版本");
            foreach (var v in _session.Services.Games.Installed.Select(g => g.MinecraftVersion).Distinct())
            {
                versionFilter.Items.Add(v);
            }

            versionFilter.SelectedIndex = 0;
            filterRow.Children.Add(versionFilter);

            var loaderFilter = new ComboBox { Width = 130, Margin = new Thickness(8, 0, 0, 0) };
            loaderFilter.Items.Add("全部加载器");
            foreach (var key in new[] { "fabric", "forge", "neoforge", "quilt" })
            {
                loaderFilter.Items.Add(key);
            }

            loaderFilter.SelectedIndex = 0;
            Grid.SetColumn(loaderFilter, 1);
            filterRow.Children.Add(loaderFilter);
            Grid.SetRow(filterRow, 1);
            root.Children.Add(filterRow);

            var info = new TextBlock
            {
                Text = "",
                FontSize = 12,
                Foreground = TextDim,
                Margin = new Thickness(0, 8, 0, 0),
                TextWrapping = TextWrapping.Wrap,
            };
            Grid.SetRow(info, 2);
            root.Children.Add(info);

            var results = new ListBox { Background = Brushes.Transparent, BorderThickness = new Thickness(0) };
            var resultsCard = Card(results);
            resultsCard.Margin = new Thickness(0, 8, 0, 0);
            Grid.SetRow(resultsCard, 3);
            root.Children.Add(resultsCard);

            var footer = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                Margin = new Thickness(0, 10, 0, 0),
            };
            var hint = new TextBlock
            {
                Text = "选中一个项目点「查看详情」，再挑游戏版本下载。",
                FontSize = 12,
                Foreground = TextDim,
                VerticalAlignment = VerticalAlignment.Center,
            };
            footer.Children.Add(hint);

            var detail = new Button
            {
                Content = "查看详情",
                Padding = new Thickness(18, 8),
                IsEnabled = false,
                Background = AccentTheme.Accent,
                Foreground = Brushes.White,
            };
            Grid.SetColumn(detail, 1);
            footer.Children.Add(detail);
            Grid.SetRow(footer, 4);
            root.Children.Add(footer);

            JsonObject? selected = null;
            var selectedName = string.Empty;

            async Task SearchAsync()
            {
                var mc = versionFilter.SelectedIndex > 0
                    ? versionFilter.Items[versionFilter.SelectedIndex]?.ToString() ?? string.Empty
                    : string.Empty;
                var loader = loaderFilter.SelectedIndex > 0 && projectType == "mod"
                    ? loaderFilter.Items[loaderFilter.SelectedIndex]?.ToString() ?? string.Empty
                    : string.Empty;

                info.Text = "搜索中…";
                results.Items.Clear();
                detail.IsEnabled = false;
                try
                {
                    var response = await _session.Services.Mods.SearchAsync(
                        query: query.Text ?? string.Empty,
                        gameVersion: mc.Length > 0 ? mc : ModrinthApi.AnyOption,
                        loader: loader.Length > 0 ? loader : ModrinthApi.AnyOption,
                        projectType: projectType,
                        limit: 20);
                    var hits = response["hits"] as JsonArray ?? new JsonArray();
                    foreach (var node in hits)
                    {
                        if (node is not JsonObject hit)
                        {
                            continue;
                        }

                        var projectId = hit["project_id"]?.GetValue<string>() ?? string.Empty;
                        var name = hit["title"]?.GetValue<string>() ?? projectId;
                        var description = hit["description"]?.GetValue<string>() ?? string.Empty;
                        var author = hit["author"]?.GetValue<string>() ?? string.Empty;
                        var downloads = hit["downloads"]?.GetValue<long>() ?? 0;
                        var iconUrl = hit["icon_url"]?.GetValue<string>() ?? string.Empty;
                        if (projectId.Length == 0)
                        {
                            continue;
                        }

                        results.Items.Add(new ListBoxItem
                        {
                            Tag = hit,
                            Content = new StackPanel
                            {
                                Children =
                                {
                                    new TextBlock
                                    {
                                        Text = name + (author.Length > 0 ? "　作者：" + author : string.Empty),
                                        FontSize = 13,
                                        FontWeight = FontWeight.SemiBold,
                                        Foreground = TextBright,
                                    },
                                    new TextBlock
                                    {
                                        Text = description + $"　·　{downloads:N0} 次下载",
                                        FontSize = 11,
                                        Foreground = TextDim,
                                        TextWrapping = TextWrapping.Wrap,
                                    },
                                },
                            },
                        });
                    }

                    info.Text = mc.Length == 0 && loader.Length == 0
                        ? $"找到 {results.Items.Count} 个结果（未按版本过滤）。"
                        : $"找到 {results.Items.Count} 个结果（版本 {mc} · {loader}）。";
                }
                catch (Exception ex)
                {
                    info.Text = "搜索失败：" + ex.Message;
                }
            }

            search.Click += (_, _) => _ = SearchAsync();
            query.KeyDown += (_, e) =>
            {
                if (e.Key == Avalonia.Input.Key.Enter)
                {
                    _ = SearchAsync();
                }
            };

            results.SelectionChanged += (_, _) =>
            {
                selected = (results.SelectedItem as ListBoxItem)?.Tag as JsonObject;
                selectedName = selected?["title"]?.GetValue<string>() ?? string.Empty;
                detail.IsEnabled = selected is not null;
            };

            results.DoubleTapped += (_, _) => OpenDetail();

            detail.Click += (_, _) => OpenDetail();
            _ = SearchAsync();
            return root;

            void OpenDetail()
            {
                if (selected is null)
                {
                    return;
                }

                var id = selected["project_id"]?.GetValue<string>() ?? string.Empty;
                if (id.Length == 0)
                {
                    return;
                }

                var author = selected["author"]?.GetValue<string>() ?? string.Empty;
                var description = selected["description"]?.GetValue<string>() ?? string.Empty;
                var downloads = selected["downloads"]?.GetValue<long>() ?? 0;
                var iconUrl = selected["icon_url"]?.GetValue<string>() ?? string.Empty;
                host.Content = BuildDetailPanel(id, selectedName, author, description, downloads, iconUrl);
            }
        }

        Control BuildDetailPanel(string projectId, string name, string author, string description,
            long downloads, string iconUrl)
        {
            var root = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,*") };

            var top = new StackPanel { Spacing = 8 };
            var back = new Button { Content = "← 返回", Padding = new Thickness(12, 5), HorizontalAlignment = HorizontalAlignment.Left };
            back.Click += (_, _) => host.Content = BuildSearchPanel();
            top.Children.Add(back);

            var header = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
            var iconBox = new Border
            {
                Width = 64,
                Height = 64,
                CornerRadius = new CornerRadius(10),
                Background = new SolidColorBrush(Color.Parse("#101512")),
                ClipToBounds = true,
            };
            header.Children.Add(iconBox);

            var titlePanel = new StackPanel
            {
                Margin = new Thickness(14, 0, 0, 0),
                Spacing = 4,
                Children =
                {
                    new TextBlock { Text = name, FontSize = 20, FontWeight = FontWeight.Bold, Foreground = TextBright },
                    new TextBlock
                    {
                        Text = (author.Length > 0 ? "作者：" + author : string.Empty)
                               + (downloads > 0 ? $"　·　{downloads:N0} 次下载" : string.Empty),
                        FontSize = 11,
                        Foreground = TextDim,
                    },
                    new TextBlock
                    {
                        Text = description,
                        FontSize = 12,
                        Foreground = new SolidColorBrush(Color.Parse("#C9D6C4")),
                        TextWrapping = TextWrapping.Wrap,
                    },
                },
            };
            Grid.SetColumn(titlePanel, 1);
            header.Children.Add(titlePanel);
            top.Children.Add(Card(header));
            root.Children.Add(top);

            var status = new TextBlock
            {
                Text = "正在获取版本列表…",
                FontSize = 12,
                Foreground = TextDim,
                Margin = new Thickness(0, 8, 0, 0),
            };
            Grid.SetRow(status, 1);
            root.Children.Add(status);

            var groupsHost = new StackPanel { Spacing = 8, Margin = new Thickness(0, 6, 0, 0) };
            var scroll = new ScrollViewer { Content = groupsHost };
            Grid.SetRow(scroll, 2);
            root.Children.Add(scroll);

            _ = LoadIconAsync(iconUrl);
            _ = LoadVersionsAsync();
            return root;

            async Task LoadIconAsync(string url)
            {
                if (string.IsNullOrEmpty(url))
                {
                    return;
                }

                try
                {
                    using var http = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(30) };
                    var bytes = await http.GetByteArrayAsync(url);
                    using var stream = new MemoryStream(bytes);
                    var bitmap = new Avalonia.Media.Imaging.Bitmap(stream);
                    iconBox.Child = new Image { Source = bitmap, Stretch = Stretch.UniformToFill };
                }
                catch (Exception)
                {
                }
            }

            async Task LoadVersionsAsync()
            {
                try
                {
                    var versions = await _session.Services.Mods.ProjectVersionsAsync(projectId);
                    var mc = _session.CurrentVersion?.MinecraftVersion ?? string.Empty;
                    var loader = projectType == "mod" ? _session.CurrentVersion?.LoaderKey ?? string.Empty : string.Empty;
                    var groups = _session.Services.Mods.GroupVersions(versions, mc, loader);
                    status.Text = $"共 {groups.Count} 个版本分组，点一行选游戏版本再下载。";
                    foreach (var group in groups)
                    {
                        groupsHost.Children.Add(BuildGroupCard(group));
                    }
                }
                catch (Exception ex)
                {
                    status.Text = "获取版本失败：" + ex.Message;
                }
            }

            Border BuildGroupCard(ModVersionGroup group)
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

                var label = $"{(group.Loader.Length > 0 ? group.Loader : "通用")} {group.GameVersion}";
                var titleText = new TextBlock
                {
                    Text = label,
                    FontSize = 13,
                    FontWeight = FontWeight.Bold,
                    Foreground = TextBright,
                    Margin = new Thickness(10, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                };
                Grid.SetColumn(titleText, 1);
                header.Children.Add(titleText);

                var count = new TextBlock
                {
                    Text = $"共 {group.Versions.Count} 个版本",
                    FontSize = 11,
                    Foreground = TextDim,
                    VerticalAlignment = VerticalAlignment.Center,
                };
                Grid.SetColumn(count, 2);
                header.Children.Add(count);

                var headerBorder = new Border
                {
                    Padding = new Thickness(12, 10),
                    Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand),
                    Child = header,
                };

                var body = new StackPanel { Spacing = 2, Margin = new Thickness(6, 0, 6, 8) };
                foreach (var version in group.Versions)
                {
                    var fileName = version["files"] is JsonArray { Count: > 0 } files
                                   && files[0] is JsonObject first
                        ? first["filename"]?.GetValue<string>() ?? version["version_number"]?.GetValue<string>() ?? "?"
                        : version["version_number"]?.GetValue<string>() ?? "?";
                    var published = version["date_published"]?.GetValue<string>() ?? string.Empty;

                    var rowButton = new Button
                    {
                        Content = new StackPanel
                        {
                            Children =
                            {
                                new TextBlock { Text = fileName, FontSize = 12, Foreground = TextBright },
                                new TextBlock { Text = published, FontSize = 10, Foreground = TextDim },
                            },
                        },
                        HorizontalAlignment = HorizontalAlignment.Stretch,
                        HorizontalContentAlignment = HorizontalAlignment.Left,
                        Background = Brushes.Transparent,
                        BorderThickness = new Thickness(0),
                        Padding = new Thickness(8, 6),
                    };
                    rowButton.Click += (_, _) => OpenTargetDialog(version);
                    body.Children.Add(rowButton);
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

            void OpenTargetDialog(JsonObject versionJson)
            {
                if (TopLevel.GetTopLevel(this) is not Window owner)
                {
                    return;
                }

                var versions = _session.Services.Games.Installed;
                var dialog = new Window
                {
                    Title = "装到哪儿？",
                    Width = 460,
                    Height = 300,
                    CanResize = false,
                    WindowStartupLocation = WindowStartupLocation.CenterOwner,
                    Background = new SolidColorBrush(Color.Parse("#131814")),
                };

                var picker = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
                foreach (var v in versions)
                {
                    picker.Items.Add(v.Name);
                }

                var startIndex = versions.ToList().FindIndex(v => v.Id == _session.CurrentVersion?.Id);
                picker.SelectedIndex = startIndex >= 0 ? startIndex : 0;

                var targetText = new TextBlock
                {
                    Text = "",
                    FontSize = 11,
                    Foreground = TextDim,
                    TextWrapping = TextWrapping.Wrap,
                };
                var statusText = new TextBlock
                {
                    Text = "",
                    FontSize = 11,
                    Foreground = new SolidColorBrush(Color.Parse("#C9D6C4")),
                    TextWrapping = TextWrapping.Wrap,
                };

                void UpdateTarget()
                {
                    if (picker.SelectedIndex < 0 || picker.SelectedIndex >= versions.Count)
                    {
                        targetText.Text = "没有可选的版本。";
                        return;
                    }

                    var target = versions[picker.SelectedIndex];
                    var dir = _session.Services.Mods.ContentDirFor(
                        _session.Settings.MinecraftDir,
                        projectType,
                        target.MinecraftVersion,
                        target.LoaderKey ?? string.Empty,
                        target);
                    targetText.Text = "会下载到：" + (dir ?? "（这个版本没有固定落点）");
                }

                picker.SelectionChanged += (_, _) => UpdateTarget();
                UpdateTarget();

                var cancel = new Button { Content = "取消", Padding = new Thickness(16, 7) };
                cancel.Click += (_, _) => dialog.Close();

                var download = new Button
                {
                    Content = "下载",
                    Padding = new Thickness(20, 7),
                    Background = AccentTheme.Accent,
                    Foreground = Brushes.White,
                };
                download.Click += async (_, _) =>
                {
                    if (picker.SelectedIndex < 0 || picker.SelectedIndex >= versions.Count)
                    {
                        return;
                    }

                    var target = versions[picker.SelectedIndex];
                    download.IsEnabled = false;
                    statusText.Text = "正在下载…";
                    try
                    {
                        var progress = new Progress<LaunchProgress>(p =>
                            Dispatcher.UIThread.Post(() => statusText.Text = p.Message));
                        var result = await _session.Services.Mods.InstallAsync(
                            versionJson,
                            _session.Settings.MinecraftDir,
                            target.MinecraftVersion,
                            target.LoaderKey ?? string.Empty,
                            target,
                            progress,
                            projectType: projectType);
                        statusText.Text = result.Message;
                        _setStatus(result.Message);
                    }
                    catch (Exception ex)
                    {
                        statusText.Text = "安装失败：" + ex.Message;
                    }
                    finally
                    {
                        download.IsEnabled = true;
                    }
                };

                dialog.Content = new StackPanel
                {
                    Margin = new Thickness(20),
                    Spacing = 10,
                    Children =
                    {
                        new TextBlock { Text = "装到哪儿？", FontSize = 18, FontWeight = FontWeight.Bold, Foreground = TextBright },
                        new TextBlock
                        {
                            Text = "选一个已经安装的版本，文件会落到它对应的目录。",
                            FontSize = 11,
                            Foreground = TextDim,
                            TextWrapping = TextWrapping.Wrap,
                        },
                        new TextBlock { Text = "装到哪个版本", FontSize = 11, Foreground = TextDim },
                        picker,
                        targetText,
                        statusText,
                        new StackPanel
                        {
                            Orientation = Orientation.Horizontal,
                            Spacing = 8,
                            HorizontalAlignment = HorizontalAlignment.Right,
                            Children = { cancel, download },
                        },
                    },
                };

                dialog.ShowDialog(owner);
            }
        }
    }
}
