using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Mosslight.Core.Services;
using Mosslight.Core.Services.Engine;

namespace Mosslight.Desktop.Views;

public partial class ModsView : UserControl
{
    private readonly Session _session;
    private readonly GameVersion _version;
    private readonly Action _back;
    private readonly Action<string> _setStatus;
    private string _modsDir = string.Empty;
    private ModsDirectory.LocalMod? _selected;

    public ModsView(Session session, GameVersion version, Action back, Action<string> setStatus,
        bool embedded = false)
    {
        _session = session;
        _version = version;
        _back = back;
        _setStatus = setStatus;
        InitializeComponent();
        HeaderPanel.IsVisible = !embedded;
        TitleText.Text = $"Mod 管理 · {version.Name}";

        if (version.Kind != VersionKind.Loader)
        {
            DirText.Text = version.Path;
            Hint.Text = "该版本不可使用 Mod：需要 Forge / Fabric / NeoForge / Quilt 这类 Mod 加载器。"
                       + "请到「下载 → Minecraft」选这个版本，在安装选项里选一个加载器装上。";
            ToggleButton.IsEnabled = false;
            DeleteButton.IsEnabled = false;
            RefreshButton.IsEnabled = false;
            FolderButton.IsEnabled = false;
            return;
        }
        _modsDir = ResolveModsDir();
        DirText.Text = _modsDir;
        Reload();
    }

    private string ResolveModsDir()
    {
        try
        {
            return _session.Services.Mods.ModsDirFor(
                _session.Settings.MinecraftDir,
                _version.MinecraftVersion,
                _version.LoaderKey ?? string.Empty,
                _version);
        }
        catch (Exception)
        {
            var baseDir = _version.Isolated && !string.IsNullOrEmpty(_version.Path)
                ? _version.Path
                : _session.Settings.MinecraftDir;
            return Path.Combine(baseDir, "mods");
        }
    }

    private void Reload()
    {
        ModList.Items.Clear();
        _selected = null;
        ToggleButton.IsEnabled = false;
        DeleteButton.IsEnabled = false;

        if (!Directory.Exists(_modsDir))
        {
            Hint.Text = "这个版本还没有 mods 文件夹。装一个加载器（Fabric / Forge 等）后再来。";
            return;
        }

        var mods = _session.Services.Mods.LocalMods(_modsDir);
        foreach (var mod in mods)
        {
            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(1, GridUnitType.Star)));
            row.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));

            var text = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                Children =
                {
                    new TextBlock
                    {
                        Text = mod.DisplayName,
                        FontSize = 13,
                        Foreground = new SolidColorBrush(Color.Parse(
                            mod.Enabled ? "#EDF3EA" : "#7C8A7A")),
                    },
                    new TextBlock
                    {
                        Text = $"{Math.Round(mod.Size / 1024.0 / 1024.0, 1)} MB · " +
                               (mod.Enabled ? "已启用" : "已禁用"),
                        FontSize = 11,
                        Foreground = new SolidColorBrush(Color.Parse("#7C8A7A")),
                    },
                },
            };
            Grid.SetColumn(text, 0);
            row.Children.Add(text);

            ModList.Items.Add(new ListBoxItem { Tag = mod, Content = row });
        }

        Hint.Text = mods.Count == 0
            ? "mods 文件夹是空的。"
            : $"共 {mods.Count} 个 mod（{mods.Count(m => m.Enabled)} 个启用）。";
    }

    private void OnModSelected(object? sender, SelectionChangedEventArgs e)
    {
        _selected = (ModList.SelectedItem as ListBoxItem)?.Tag as ModsDirectory.LocalMod;
        ToggleButton.IsEnabled = _selected is not null;
        DeleteButton.IsEnabled = _selected is not null;
        ToggleButton.Content = _selected is { Enabled: true } ? "禁用" : "启用";
    }

    private void OnToggleClick(object? sender, RoutedEventArgs e)
    {
        if (_selected is null)
        {
            return;
        }

        var target = !_selected.Enabled;
        var error = _session.Services.Mods.SetEnabled(_selected.Path, target);
        if (error is not null)
        {
            Hint.Text = "操作失败：" + error;
            return;
        }

        _setStatus($"已{(target ? "启用" : "禁用")}「{_selected.DisplayName}」。");
        Reload();
    }

    private void OnDeleteClick(object? sender, RoutedEventArgs e)
    {
        if (_selected is null)
        {
            return;
        }

        var name = _selected.DisplayName;
        if (!_session.Services.Mods.Delete(_selected.Path))
        {
            Hint.Text = "删不掉这个文件（可能被游戏占用）。";
            return;
        }

        _setStatus($"已删除「{name}」。");
        Reload();
    }

    private void OnFolderClick(object? sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(_modsDir);
            Process.Start(new ProcessStartInfo { FileName = _modsDir, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Hint.Text = "打不开文件夹：" + ex.Message;
        }
    }

    private void OnRefreshClick(object? sender, RoutedEventArgs e) => Reload();

    private void OnBackClick(object? sender, RoutedEventArgs e) => _back();
}
