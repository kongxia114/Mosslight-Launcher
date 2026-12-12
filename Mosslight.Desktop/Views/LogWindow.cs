using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace Mosslight.Desktop.Views;

public sealed class LogWindow : Window
{
    private readonly Session _session;
    private readonly TextBox _output;
    private readonly CheckBox _autoScroll;
    private readonly List<string> _lines = new();
    private EventHandler<string>? _handler;

    public LogWindow(Session session)
    {
        _session = session;
        Title = "日志";
        Width = 900;
        Height = 560;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = new SolidColorBrush(Color.Parse("#0F1210"));

        _output = new TextBox
        {
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.NoWrap,
            FontFamily = new FontFamily("Consolas,monospace"),
            FontSize = 12,
            Background = new SolidColorBrush(Color.Parse("#101512")),
            Foreground = new SolidColorBrush(Color.Parse("#C9D6C4")),
        };

        _autoScroll = new CheckBox
        {
            Content = "自动滚动",
            IsChecked = true,
            Foreground = new SolidColorBrush(Color.Parse("#C9D6C4")),
            VerticalAlignment = VerticalAlignment.Center,
        };

        var toolbar = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 12,
            Margin = new Thickness(0, 0, 0, 8),
            Children =
            {
                _autoScroll,
                MakeButton("清空", () =>
                {
                    _lines.Clear();
                    _output.Text = string.Empty;
                }),
                MakeButton("复制全部", () =>
                {
                    if (TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard)
                    {
                        _ = clipboard.SetTextAsync(string.Join(Environment.NewLine, _lines));
                    }
                }),
            },
        };

        Content = new Grid
        {
            Margin = new Thickness(16),
            RowDefinitions = new RowDefinitions("Auto,*"),
            Children =
            {
                toolbar,
                Place(_output, 1),
            },
        };

        LoadTail();
        _handler = (_, line) => Dispatcher.UIThread.Post(() => Append(line));
        _session.Services.Launch.GameOutput += _handler;
        Closed += (_, _) =>
        {
            if (_handler is not null)
            {
                _session.Services.Launch.GameOutput -= _handler;
            }
        };
    }

    private static T Place<T>(T control, int row) where T : Control
    {
        Grid.SetRow(control, row);
        return control;
    }

    private static Button MakeButton(string text, Action action)
    {
        var button = new Button { Content = text, Padding = new Thickness(12, 5) };
        button.Click += (_, _) => action();
        return button;
    }

    private void Append(string line)
    {
        _lines.Add(line);
        if (_lines.Count > 5000)
        {
            _lines.RemoveRange(0, 1000);
        }

        _output.Text = string.Join(Environment.NewLine, _lines);
        if (_autoScroll.IsChecked == true)
        {
            _output.CaretIndex = _output.Text?.Length ?? 0;
        }
    }

    private void LoadTail()
    {
        try
        {
            var dir = Path.Combine(AppContext.BaseDirectory, "Logs");
            if (!Directory.Exists(dir))
            {
                return;
            }

            var latest = new DirectoryInfo(dir).GetFiles("*.log")
                .OrderByDescending(f => f.LastWriteTimeUtc)
                .FirstOrDefault();
            if (latest is null)
            {
                return;
            }

            foreach (var line in File.ReadLines(latest.FullName).TakeLast(300))
            {
                _lines.Add(line);
            }

            _output.Text = string.Join(Environment.NewLine, _lines);
            _output.CaretIndex = _output.Text?.Length ?? 0;
        }
        catch (Exception)
        {
        }
    }
}
