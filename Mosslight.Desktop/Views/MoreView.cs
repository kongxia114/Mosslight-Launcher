using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Mosslight.Core.Services;

namespace Mosslight.Desktop.Views;

public sealed class MoreView : UserControl
{
    private static readonly IBrush TextBright = new SolidColorBrush(Color.Parse("#EDF3EA"));
    private static readonly IBrush TextDim = new SolidColorBrush(Color.Parse("#7C8A7A"));
    private static readonly IBrush CardBg = new SolidColorBrush(Color.Parse("#151A16"));
    private static readonly IBrush CardBorder = new SolidColorBrush(Color.Parse("#22301F"));

    private const string Repo = "https://github.com/kongxia114/Mosslight-Launcher";

    public MoreView(Session session, Action back, Action<string> setStatus)
    {
        Content = new ScrollViewer
        {
            Content = new StackPanel
            {
                Margin = new Thickness(24, 18),
                Spacing = 12,
                Children =
                {
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Spacing = 12,
                        Children =
                        {
                            MakeButton("← 返回", back),
                            new TextBlock
                            {
                                Text = "更多",
                                FontSize = 22,
                                FontWeight = FontWeight.Bold,
                                Foreground = TextBright,
                                VerticalAlignment = VerticalAlignment.Center,
                            },
                        },
                    },
                    Section("关于", new Control[]
                    {
                        Row("Mosslight", "当前版本：" + Mosslight.Core.AppInfo.AppVersion,
                            "GitHub 主页", () => Open(Repo), "app"),
                        Row("神秘纳西妲", "Mosslight Launcher 的开发者", "GitHub 主页",
                            () => Open("https://github.com/kongxia114"), "author"),
                        Row("空夏114的战雷TV", "负责宣传", "B 站主页",
                            () => Open("https://space.bilibili.com/"), "promo"),
                    }),
                    Section("特别鸣谢", new Control[]
                    {
                        Row("BMCLAPI", "提供原版和加载器的下载镜像", "访问镜像",
                            () => Open("https://bmclapi2.bangbang93.com/"), "bmclapi"),
                        Row("Modrinth", "提供社区资源（模组 / 整合包 / 资源包 / 光影）的搜索与下载", "打开 Modrinth",
                            () => Open("https://modrinth.com/"), "modrinth"),
                        Row("LittleSkin", "提供第三方登录与皮肤服务", "打开 LittleSkin",
                            () => Open("https://littleskin.cn/"), "littleskin"),
                        Row("authlib-injector", "第三方账户进游戏时用的认证注入", "GitHub 页面",
                            () => Open("https://github.com/yushijinhun/authlib-injector"), "authlib"),
                        Row("Lucide", "界面里全部线性图标", "打开 Lucide",
                            () => Open("https://lucide.dev/"), "lucide"),
                        Row("Plain Craft Launcher 2", "界面与交互的参考", "GitHub 页面",
                            () => Open("https://github.com/Hex-Dragon/PCL2"), "pcl"),
                    }),
                    Section("帮助与反馈", new Control[]
                    {
                        Row("帮助与常见问题", "安装、启动和第三方登录的常见问题", "打开 README",
                            () => Open(Repo + "#readme"), "help"),
                        Row("反馈问题", "遇到问题就开一个 Bug report", "提交 Bug",
                            () => Open(Repo + "/issues/new"), "issue"),
                        Row("功能建议", "想要什么新功能，直接开一个请求", "提建议",
                            () => Open(Repo + "/issues/new"), "idea"),
                        Row("日志", "查看启动器日志和游戏输出", "打开日志",
                            () => ShowLog(session), "log"),
                        Row("打开日志文件夹", "Logs 目录", "打开文件夹",
                            () => OpenFolder(Path.Combine(AppContext.BaseDirectory, "Logs"), setStatus), "folder"),
                    }),
                },
            },
        };
    }

    private static Control Section(string title, IReadOnlyList<Control> rows)
    {
        var panel = new StackPanel { Spacing = 6 };
        panel.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 14,
            FontWeight = FontWeight.Bold,
            Foreground = TextBright,
            Margin = new Thickness(2, 0, 0, 4),
        });
        foreach (var row in rows)
        {
            panel.Children.Add(row);
        }

        return new Border
        {
            CornerRadius = new CornerRadius(10),
            Background = CardBg,
            BorderBrush = CardBorder,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(14),
            Child = panel,
        };
    }

    private static Control Row(string title, string subtitle, string action, Action onClick,
        string? icon = null)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
        if (!string.IsNullOrEmpty(icon))
        {
            var visual = IconFor(icon!);
            if (visual is not null)
            {
                visual.Margin = new Thickness(0, 0, 12, 0);
                visual.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(visual, 0);
                grid.Children.Add(visual);
            }
        }

        var textPanel = new StackPanel
        {
            Children =
            {
                new TextBlock { Text = title, FontSize = 13, Foreground = TextBright },
                new TextBlock
                {
                    Text = subtitle,
                    FontSize = 11,
                    Foreground = TextDim,
                    TextWrapping = TextWrapping.Wrap,
                },
            },
        };
        Grid.SetColumn(textPanel, 1);
        grid.Children.Add(textPanel);

        var button = new Button { Content = action, Padding = new Thickness(14, 5), VerticalAlignment = VerticalAlignment.Center };
        button.Click += (_, _) => onClick();
        Grid.SetColumn(button, 2);
        grid.Children.Add(button);

        return new Border
        {
            CornerRadius = new CornerRadius(8),
            Background = new SolidColorBrush(Color.Parse("#101512")),
            Padding = new Thickness(12, 8),
            Child = grid,
        };
    }

    private static Button MakeButton(string text, Action onClick)
    {
        var button = new Button
        {
            Content = text,
            Padding = new Thickness(12, 5),
            VerticalAlignment = VerticalAlignment.Center,
        };
        button.Click += (_, _) => onClick();
        return button;
    }

    private static Control? IconFor(string name)
    {
        var geometryKey = name switch
        {
            "help" => "Icon.CircleHelp",
            "issue" => "Icon.MessageCircle",
            "idea" => "Icon.Lightbulb",
            "log" => "Icon.Boxes",
            "folder" => "Icon.Download",
            _ => null,
        };

        if (geometryKey is not null)
        {
            return new Avalonia.Controls.Shapes.Path
            {
                Data = Application.Current!.FindResource(geometryKey) as Geometry ?? Geometry.Parse("M4,4 L20,20"),
                Stroke = new SolidColorBrush(Color.Parse("#9FB39C")),
                StrokeThickness = 2,
                StrokeJoin = PenLineJoin.Round,
                StrokeLineCap = PenLineCap.Round,
                Width = 24,
                Height = 24,
                Stretch = Stretch.Uniform,
            };
        }

        var bitmap = Load(name);
        return bitmap is null ? null : new Image { Source = bitmap, Width = 30, Height = 30 };
    }

    private static Bitmap? Load(string name)
    {
        try
        {
            using var stream = AssetLoader.Open(new Uri($"avares://Mosslight/Assets/credits/{name}.png"));
            return new Bitmap(stream);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static void Open(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });
        }
        catch (Exception)
        {
        }
    }

    private static void OpenFolder(string dir, Action<string> setStatus)
    {
        try
        {
            Directory.CreateDirectory(dir);
            Process.Start(new ProcessStartInfo { FileName = dir, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            setStatus("打不开目录：" + ex.Message);
        }
    }

    private void ShowLog(Session session)
    {
        if (TopLevel.GetTopLevel(this) is Window owner)
        {
            new LogWindow(session).Show(owner);
        }
    }
}
