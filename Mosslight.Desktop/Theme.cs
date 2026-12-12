using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Mosslight.Core.Settings;

namespace Mosslight.Desktop;

public static class AccentTheme
{
    public static readonly (string Name, string Hex)[] Presets =
    {
        ("默认", "#2F7D3A"),
        ("青金石", "#3F6FD1"),
        ("钻石", "#2FB7B0"),
        ("仙人掌", "#6B9A3A"),
        ("金锭", "#D9A227"),
        ("紫水晶", "#8A63D2"),
        ("红石", "#C43B3B"),
    };

    public static IBrush Accent { get; private set; } = new SolidColorBrush(Color.Parse("#2F7D3A"));

    public static void Apply(string? hex)
    {
        var color = Color.Parse(string.IsNullOrWhiteSpace(hex) ? "#2F7D3A" : hex);
        Accent = new SolidColorBrush(color);

        if (Application.Current is { } app)
        {
            app.Resources["AccentBrush"] = Accent;
            app.Resources["AccentHoverBrush"] = new SolidColorBrush(Lighten(color, 0.12));
        }
    }

    public static void Apply(AppSettings settings) => Apply(settings.AccentColor);

    public static void Set(AppSettings settings, string hex)
    {
        settings.AccentColor = hex;
        Apply(hex);
    }

    private static Color Lighten(Color color, double amount)
    {
        byte Mix(byte channel) => (byte)Math.Clamp(channel + 255 * amount, 0, 255);
        return Color.FromArgb(color.A, Mix(color.R), Mix(color.G), Mix(color.B));
    }
}
