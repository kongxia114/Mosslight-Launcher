using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Mosslight.Core.Services;

namespace Mosslight.Desktop.Views;

public sealed class VersionDetailView : UserControl
{
    private static readonly IBrush TextBright = new SolidColorBrush(Color.Parse("#EDF3EA"));
    private static readonly IBrush TextDim = new SolidColorBrush(Color.Parse("#7C8A7A"));
    private static readonly IBrush CardBg = new SolidColorBrush(Color.Parse("#151A16"));
    private static readonly IBrush CardBorder = new SolidColorBrush(Color.Parse("#22301F"));
    private static readonly IBrush ActiveTab = new SolidColorBrush(Color.Parse("#1F2C21"));

    public VersionDetailView(Session session, GameVersion version, Action back,
        Action<string> setStatus, string initialTab = "overview")
    {
        var host = new ContentControl();
        var tabs = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };

        var settingsView = new VersionSettingsView(session, version, back, setStatus, embedded: true);
        var modsView = version.Kind == VersionKind.Loader
            ? new ModsView(session, version, back, setStatus, embedded: true)
            : null;
        var overview = BuildOverview();

        Button Tab(string text, string key)
        {
            var button = new Button
            {
                Content = text,
                Padding = new Thickness(18, 8),
                Background = Brushes.Transparent,
                Tag = key,
            };
            button.Click += (_, _) => Show(key);
            tabs.Children.Add(button);
            return button;
        }

        var overviewTab = Tab("概览", "overview");
        var settingsTab = Tab("设置", "settings");
        var modsTab = Tab("Mod 管理", "mods");

        var backButton = new Button { Content = "← 返回", Padding = new Thickness(12, 6) };
        backButton.Click += (_, _) => back();

        var title = new TextBlock
        {
            Text = version.Name,
            FontSize = 22,
            FontWeight = FontWeight.Bold,
            Foreground = TextBright,
            VerticalAlignment = VerticalAlignment.Center,
        };

        Content = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,Auto,*"),
            Margin = new Thickness(24, 18),
            Children =
            {
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 12,
                    Children = { backButton, title },
                },
                Place(tabs, 1),
                Place(host, 2),
            },
        };

        Show(initialTab);

        void Show(string key)
        {
            if (key == "mods" && modsView is null)
            {
                key = "overview";
            }

            host.Content = key switch
            {
                "settings" => settingsView,
                "mods" => modsView,
                _ => overview,
            };

            foreach (var child in tabs.Children)
            {
                if (child is Button button)
                {
                    button.Background = (string?)button.Tag == key ? ActiveTab : Brushes.Transparent;
                }
            }
        }

        Control BuildOverview()
        {
            var panel = new StackPanel { Spacing = 12, Margin = new Thickness(0, 12, 0, 0) };

            panel.Children.Add(Card(new StackPanel
            {
                Spacing = 8,
                Children =
                {
                    new TextBlock { Text = "版本信息", FontSize = 15, FontWeight = FontWeight.Bold, Foreground = TextBright },
                    InfoRow("名称", version.Name),
                    InfoRow("文件夹", version.Path),
                    InfoRow("类型 / 加载器", (version.Kind == VersionKind.Loader
                        ? (string.IsNullOrEmpty(version.Loader) ? "加载器" : version.Loader)
                        : "原版") + " · " + version.Type),
                    InfoRow("隔离", session.Settings.IsFavoriteVersion(version.Path)
                        ? "（收藏）"
                        : "跟随该版本的扫描结果"),
                },
            }));

            var shortcuts = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            shortcuts.Children.Add(Shortcut("版本文件夹", version.Path));
            shortcuts.Children.Add(Shortcut("存档文件夹", Path.Combine(GameDir(), "saves")));
            shortcuts.Children.Add(Shortcut("Mod 文件夹", Path.Combine(GameDir(), "mods")));
            shortcuts.Children.Add(Shortcut("截图文件夹", Path.Combine(GameDir(), "screenshots")));
            panel.Children.Add(Card(new StackPanel
            {
                Spacing = 8,
                Children =
                {
                    new TextBlock { Text = "快捷方式", FontSize = 15, FontWeight = FontWeight.Bold, Foreground = TextBright },
                    shortcuts,
                },
            }));

            var launch = new Button
            {
                Content = "启动这个版本",
                Padding = new Thickness(20, 10),
                Background = AccentTheme.Accent,
                Foreground = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Left,
            };
            var launchHint = new TextBlock { Text = "", FontSize = 11, Foreground = TextDim };
            launch.Click += async (_, _) =>
            {
                launch.IsEnabled = false;
                try
                {
                    var progress = new Progress<LaunchProgress>(p =>
                        Dispatcher.UIThread.Post(() => launchHint.Text = p.Message));
                    var result = await session.LaunchAsync(version, progress);
                    launchHint.Text = result.Message;
                    setStatus(result.Message);
                }
                catch (Exception ex)
                {
                    launchHint.Text = "启动失败：" + ex.Message;
                }
                finally
                {
                    launch.IsEnabled = true;
                }
            };
            panel.Children.Add(launch);
            panel.Children.Add(launchHint);
            return panel;

            string GameDir() => version.Isolated && version.Path.Length > 0
                ? version.Path
                : session.Settings.MinecraftDir;
        }
    }

    private static Control Place(Control control, int row)
    {
        Grid.SetRow(control, row);
        return control;
    }

    private static Border Card(Control child)
        => new()
        {
            CornerRadius = new CornerRadius(10),
            Background = CardBg,
            BorderBrush = CardBorder,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(16),
            Child = child,
        };

    private static Control InfoRow(string label, string value)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("120,*") };
        grid.Children.Add(new TextBlock { Text = label, FontSize = 12, Foreground = TextDim });
        var valueText = new TextBlock { Text = value, FontSize = 12, Foreground = TextBright, TextWrapping = TextWrapping.Wrap };
        Grid.SetColumn(valueText, 1);
        grid.Children.Add(valueText);
        return grid;
    }

    private static Button Shortcut(string text, string dir)
    {
        var button = new Button { Content = text, Padding = new Thickness(14, 7) };
        button.Click += (_, _) =>
        {
            try
            {
                Directory.CreateDirectory(dir);
                Process.Start(new ProcessStartInfo { FileName = dir, UseShellExecute = true });
            }
            catch (Exception)
            {
            }
        };
        return button;
    }
}
