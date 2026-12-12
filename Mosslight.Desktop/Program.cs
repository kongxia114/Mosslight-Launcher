using Avalonia;

namespace Mosslight.Desktop;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] == "--page" && i + 1 < args.Length)
            {
                Startup.Page = args[++i];
            }
            else if (args[i] == "--dir" && i + 1 < args.Length)
            {
                Startup.Dir = args[++i];
            }
            else if (args[i] == "--shot" && i + 1 < args.Length)
            {
                Startup.ShotPath = args[++i];
            }
        }

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .LogToTrace();
}
