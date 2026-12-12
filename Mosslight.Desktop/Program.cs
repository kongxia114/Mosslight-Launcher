using Avalonia;

namespace Mosslight.Desktop;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--page" when i + 1 < args.Length:
                    Startup.Page = args[++i];
                    break;
                case "--dir" when i + 1 < args.Length:
                    Startup.Dir = args[++i];
                    break;
                case "--shot" when i + 1 < args.Length:
                    Startup.ShotPath = args[++i];
                    break;
                case "--download-key" when i + 1 < args.Length:
                    Startup.DownloadKey = args[++i];
                    break;
                case "--shot-wait" when i + 1 < args.Length:
                    if (int.TryParse(args[++i], out var waitMs))
                    {
                        Startup.ShotWait = waitMs;
                    }

                    break;
            }
        }

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .LogToTrace();
}
