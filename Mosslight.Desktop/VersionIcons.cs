using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Mosslight.Core.Services;

namespace Mosslight.Desktop;

public static class VersionIcons
{
    private static readonly (string Key, string Name)[] LoaderIcons =
    {
        ("neoforge", "neoforge"),
        ("cleanroom", "cleanroom"),
        ("optifabric", "optifine"),
        ("labymod", "labymod"),
        ("forge", "forge"),
        ("fabric", "fabric"),
        ("quilt", "quilt"),
        ("optifine", "optifine"),
    };

    private static readonly Dictionary<string, string> TypeIcons = new(StringComparer.Ordinal)
    {
        ["release"] = "vanilla",
        ["snapshot"] = "snapshot",
        ["old_alpha"] = "old",
        ["old_beta"] = "old",
    };

    private static readonly Dictionary<string, Bitmap?> Cache = new(StringComparer.Ordinal);

    public static string NameFor(string type = "", string loader = "", bool pack = false)
    {
        if (pack)
        {
            return "pack";
        }

        var text = (loader ?? string.Empty).ToLowerInvariant();
        foreach (var (key, name) in LoaderIcons)
        {
            if (text.Contains(key, StringComparison.Ordinal))
            {
                return name;
            }
        }

        return TypeIcons.TryGetValue(type ?? string.Empty, out var typeName) ? typeName : string.Empty;
    }

    public static string NameFor(GameVersion version)
        => NameFor(version.Type, version.LoaderKey ?? version.Loader, version.Kind == VersionKind.Pack);

    public static Bitmap? Load(string name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return null;
        }

        if (Cache.TryGetValue(name, out var cached))
        {
            return cached;
        }

        try
        {
            using var stream = AssetLoader.Open(
                new Uri($"avares://Mosslight/Assets/icons/version/{name}.png"));
            var bitmap = new Bitmap(stream);
            Cache[name] = bitmap;
            return bitmap;
        }
        catch (Exception)
        {
            Cache[name] = null;
            return null;
        }
    }
}
