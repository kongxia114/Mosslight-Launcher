using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Mosslight.Desktop.Views;

public sealed class AboutWindow : Window
{
    public AboutWindow()
    {
        Title = "关于 Mosslight";
        Width = 560;
        Height = 420;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = new SolidColorBrush(Color.Parse("#0F1210"));

        Content = new Border
        {
            Margin = new Thickness(20),
            Padding = new Thickness(22),
            CornerRadius = new CornerRadius(10),
            Background = new SolidColorBrush(Color.Parse("#151A16")),
            BorderBrush = new SolidColorBrush(Color.Parse("#22301F")),
            BorderThickness = new Thickness(1),
            Child = new StackPanel
            {
                Spacing = 8,
                Children =
                {
                    new TextBlock
                    {
                        Text = "Mosslight Launcher 2",
                        FontSize = 22,
                        FontWeight = FontWeight.Bold,
                        Foreground = new SolidColorBrush(Color.Parse("#EDF3EA")),
                    },
                    new TextBlock
                    {
                        Text = Mosslight.Core.AppInfo.AppVersion + " · Linux（Avalonia）版",
                        FontSize = 12,
                        Foreground = new SolidColorBrush(Color.Parse("#7C8A7A")),
                    },
                    new TextBlock
                    {
                        Text = "一个用 C# 写的 Minecraft 启动器：扫本地版本、装原版与加载器、管账户、启动游戏。",
                        TextWrapping = TextWrapping.Wrap,
                        FontSize = 13,
                        Margin = new Thickness(0, 8, 0, 0),
                        Foreground = new SolidColorBrush(Color.Parse("#D6E0D2")),
                    },
                    new TextBlock
                    {
                        Text = "本软件以 MIT 许可证分发。",
                        FontSize = 12,
                        Margin = new Thickness(0, 8, 0, 0),
                        Foreground = new SolidColorBrush(Color.Parse("#9FB39C")),
                    },
                    new TextBlock
                    {
                        Text = "不是 Minecraft 官方产品，与 Mojang Studios / Microsoft 没有隶属关系。",
                        TextWrapping = TextWrapping.Wrap,
                        FontSize = 12,
                        Foreground = new SolidColorBrush(Color.Parse("#7C8A7A")),
                    },
                    new TextBlock
                    {
                        Text = "界面图标：Lucide（ISC）；版本类型图标：PCL2-CE（GPL-3.0）；库：.NET / Avalonia（MIT）。",
                        TextWrapping = TextWrapping.Wrap,
                        FontSize = 12,
                        Margin = new Thickness(0, 8, 0, 0),
                        Foreground = new SolidColorBrush(Color.Parse("#7C8A7A")),
                    },
                },
            },
        };
    }
}
