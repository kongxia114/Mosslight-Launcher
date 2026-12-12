using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Mosslight.Core.Services;
using Avalonia.Layout;

namespace Mosslight.Desktop.Views;

public sealed class MoreView : UserControl
{
    public MoreView(Session session, Action back, Action<string> setStatus)
    {
        Content = new StackPanel
        {
            Margin = new Thickness(28, 22),
            Spacing = 14,
            Children =
            {
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 14,
                    Children =
                    {
                        MakeButton("← 返回", back, false),
                        new TextBlock
                        {
                            Text = "更多",
                            FontSize = 26,
                            FontWeight = FontWeight.Bold,
                            Foreground = new SolidColorBrush(Color.Parse("#EDF3EA")),
                            VerticalAlignment = VerticalAlignment.Center,
                        },
                    },
                },
                MakeButton("关于 Mosslight", () =>
                {
                    if (TopLevel.GetTopLevel(this) is Window owner)
                    {
                        _ = new AboutWindow().ShowDialog(owner);
                    }
                }, true),
                MakeButton("日志", () =>
                {
                    if (TopLevel.GetTopLevel(this) is Window owner)
                    {
                        new LogWindow(session).Show(owner);
                    }
                }, true),
                MakeButton("打开日志文件夹", () =>
                {
                    var dir = Path.Combine(AppContext.BaseDirectory, "Logs");
                    try
                    {
                        Directory.CreateDirectory(dir);
                        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                        {
                            FileName = dir,
                            UseShellExecute = true,
                        });
                    }
                    catch (Exception ex)
                    {
                        setStatus("打不开日志目录：" + ex.Message);
                    }
                }, true),
                new TextBlock
                {
                    Text = "个性化（背景图 / 主题色 / 窗口动画）在 W3 后续接入。",
                    FontSize = 12,
                    Foreground = new SolidColorBrush(Color.Parse("#7C8A7A")),
                    TextWrapping = TextWrapping.Wrap,
                },
            },
        };
    }

    private static Button MakeButton(string text, Action action, bool wide)
    {
        var button = new Button
        {
            Content = text,
            HorizontalAlignment = wide ? HorizontalAlignment.Stretch : HorizontalAlignment.Left,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Padding = new Thickness(14, 10),
        };
        button.Click += (_, _) => action();
        return button;
    }
}
