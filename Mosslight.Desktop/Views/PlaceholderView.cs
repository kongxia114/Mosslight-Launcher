using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Mosslight.Desktop.Views;

public sealed class PlaceholderView : UserControl
{
    public PlaceholderView(string title, string message)
    {
        Content = new Border
        {
            Margin = new Thickness(28),
            Padding = new Thickness(24),
            CornerRadius = new CornerRadius(10),
            Background = new SolidColorBrush(Color.Parse("#151A16")),
            BorderBrush = new SolidColorBrush(Color.Parse("#22301F")),
            BorderThickness = new Thickness(1),
            Child = new StackPanel
            {
                Children =
                {
                    new TextBlock
                    {
                        Text = title,
                        FontSize = 22,
                        FontWeight = FontWeight.Bold,
                        Foreground = new SolidColorBrush(Color.Parse("#EDF3EA")),
                    },
                    new TextBlock
                    {
                        Text = message,
                        Margin = new Thickness(0, 10, 0, 0),
                        FontSize = 13,
                        TextWrapping = TextWrapping.Wrap,
                        Foreground = new SolidColorBrush(Color.Parse("#9FB39C")),
                    },
                },
            },
        };
    }
}
