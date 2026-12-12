using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Mosslight.Core.Services;
using Mosslight.Core.Services.Engine;
using System.Text;
using Avalonia.Platform.Storage;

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

            var advancedStatus = new TextBlock
            {
                Text = "",
                FontSize = 11,
                Foreground = TextDim,
                TextWrapping = TextWrapping.Wrap,
            };

            var advancedRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            var repair = new Button { Content = "补全缺失的文件", Padding = new Thickness(14, 7) };
            var exportScript = new Button { Content = "导出启动脚本", Padding = new Thickness(14, 7) };
            var delete = new Button
            {
                Content = "删除版本",
                Padding = new Thickness(14, 7),
                Foreground = new SolidColorBrush(Color.Parse("#E06C6C")),
            };
            advancedRow.Children.Add(repair);
            advancedRow.Children.Add(exportScript);
            advancedRow.Children.Add(delete);

            repair.Click += async (_, _) =>
            {
                repair.IsEnabled = false;
                advancedStatus.Text = "正在检查缺失的库…";
                try
                {
                    var vj = VersionJsonLoader.Load(session.Settings.MinecraftDir, version.Id);
                    var raw = new System.Text.Json.Nodes.JsonObject
                    {
                        ["libraries"] = vj.Libraries.DeepClone(),
                    };
                    var result = await GameRepair.RepairAsync(
                        session.Settings.MinecraftDir,
                        raw,
                        line => Dispatcher.UIThread.Post(() => advancedStatus.Text = line),
                        maxWorkers: session.Settings.EffectiveThreads,
                        source: session.Settings.DownloadSource);
                    advancedStatus.Text = result.Failed.Count == 0
                        ? $"补全完成：{result.Repaired} 个文件。"
                        : $"补了 {result.Repaired} 个，失败 {result.Failed.Count} 个：" +
                          string.Join("、", result.Failed.Take(3));
                }
                catch (Exception ex)
                {
                    advancedStatus.Text = "补全失败：" + ex.Message;
                }
                finally
                {
                    repair.IsEnabled = true;
                }
            };

            exportScript.Click += async (_, _) =>
            {
                var plan = session.BuildLaunchPlan(version, out var error);
                if (plan is null)
                {
                    advancedStatus.Text = "导出失败：" + (error ?? "拼不出启动命令");
                    return;
                }

                var storage = TopLevel.GetTopLevel(this)?.StorageProvider;
                if (storage is null)
                {
                    return;
                }

                var files = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
                {
                    Title = "保存启动脚本",
                    SuggestedFileName = version.Id + ".sh",
                    DefaultExtension = "sh",
                    FileTypeChoices = new[]
                    {
                        new FilePickerFileType("Shell 脚本") { Patterns = new[] { "*.sh" } },
                    },
                });
                var path = files?.TryGetLocalPath();
                if (string.IsNullOrWhiteSpace(path))
                {
                    return;
                }

                try
                {
                    var text = BuildShellScript(plan);
                    await File.WriteAllTextAsync(path, text, new UTF8Encoding(false));
                    advancedStatus.Text = "已导出脚本：" + path + "（脚本里有当前账户的登录凭据，别外发）";
                }
                catch (Exception ex)
                {
                    advancedStatus.Text = "写文件失败：" + ex.Message;
                }
            };

            delete.Click += async (_, _) =>
            {
                if (TopLevel.GetTopLevel(this) is not Window owner)
                {
                    return;
                }

                var confirmed = await ConfirmDelete(owner);
                if (!confirmed)
                {
                    return;
                }

                try
                {
                    if (Directory.Exists(version.Path))
                    {
                        Directory.Delete(version.Path, recursive: true);
                    }

                    await session.RefreshAsync();
                    back();
                }
                catch (Exception ex)
                {
                    advancedStatus.Text = "删除失败：" + ex.Message;
                }
            };

            panel.Children.Add(Card(new StackPanel
            {
                Spacing = 8,
                Children =
                {
                    new TextBlock { Text = "高级管理", FontSize = 15, FontWeight = FontWeight.Bold, Foreground = TextBright },
                    advancedRow,
                    advancedStatus,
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

    private static string BuildShellScript(LaunchPlan plan)
    {
        var sb = new StringBuilder();
        sb.AppendLine("#!/usr/bin/env bash");
        sb.AppendLine("# 由 Mosslight 导出；包含当前账户的登录凭据，请勿外发。");
        sb.AppendLine("set -e");
        sb.AppendLine("cd " + Quote(plan.WorkingDirectory));
        var args = plan.Args.Select(Quote);
        sb.AppendLine(string.Join(" \\" + Environment.NewLine + "  ", args));
        return sb.ToString();
    }

    private static string Quote(string value)
        => "'" + value.Replace("'", "'\\''") + "'";

    private static Task<bool> ConfirmDelete(Window owner)
    {
        var dialog = new Window
        {
            Title = "删除版本",
            Width = 420,
            Height = 190,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = new SolidColorBrush(Color.Parse("#131814")),
        };

        var result = false;
        var cancel = new Button { Content = "取消", Padding = new Thickness(16, 7) };
        var ok = new Button
        {
            Content = "删除",
            Padding = new Thickness(18, 7),
            Background = new SolidColorBrush(Color.Parse("#C43B3B")),
            Foreground = Brushes.White,
        };
        cancel.Click += (_, _) => dialog.Close();
        ok.Click += (_, _) =>
        {
            result = true;
            dialog.Close();
        };

        dialog.Content = new StackPanel
        {
            Margin = new Thickness(20),
            Spacing = 10,
            Children =
            {
                new TextBlock { Text = "删除这个版本？", FontSize = 17, FontWeight = FontWeight.Bold, Foreground = TextBright },
                new TextBlock
                {
                    Text = "会连同 versions 下这个版本的文件夹一起删掉，不可恢复。",
                    FontSize = 12,
                    Foreground = TextDim,
                    TextWrapping = TextWrapping.Wrap,
                },
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Children = { cancel, ok },
                },
            },
        };

        var completed = new TaskCompletionSource<bool>();
        dialog.Closed += (_, _) => completed.TrySetResult(result);
        dialog.ShowDialog(owner);
        return completed.Task;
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
