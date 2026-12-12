using Avalonia.Controls;
using Avalonia.Interactivity;
using Mosslight.Core.Services;
using Mosslight.Core.Services.Engine;

namespace Mosslight.Desktop.Views;

public partial class VersionSettingsView : UserControl
{
    private readonly Session _session;
    private readonly GameVersion _version;
    private readonly Action _back;
    private readonly Action<string> _setStatus;

    public VersionSettingsView(Session session, GameVersion version, Action back, Action<string> setStatus,
        bool embedded = false)
    {
        _session = session;
        _version = version;
        _back = back;
        _setStatus = setStatus;
        InitializeComponent();
        HeaderPanel.IsVisible = !embedded;

        Title.Text = version.Name;
        InfoName.Text = version.Name;
        InfoPath.Text = version.Path;
        InfoType.Text = $"{(string.IsNullOrEmpty(version.LoaderKey) ? "原版" : version.Loader)} · {version.Type}";

        IsolationCombo.Items.Add(new ComboBoxItem { Content = "跟随自动判断" });
        IsolationCombo.Items.Add(new ComboBoxItem { Content = "开启（存档 / mods 在版本目录）" });
        IsolationCombo.Items.Add(new ComboBoxItem { Content = "关闭（跟其它版本共用 .minecraft）" });

        Load();
    }

    private void Load()
    {
        var custom = _session.Services.VersionSettings.Get(_version.Id);
        var effective = _session.Services.VersionSettings.Resolve(
            _version.Id, _session.Services.VersionSettings.LauncherDefaults());

        IsolationCombo.SelectedIndex = custom.Isolated switch
        {
            true => 1,
            false => 2,
            _ => 0,
        };

        var isolatedEffective = custom.Isolated ?? _version.Isolated;
        InfoIsolation.Text = isolatedEffective
            ? "开启（存档 / mods 都在版本自己的目录里）"
            : "关闭（跟其它版本共用 .minecraft 下的存档和 mods）";

        WindowTitleBox.Text = custom.WindowTitle ?? string.Empty;
        CustomInfoBox.Text = custom.CustomInfo ?? string.Empty;
        JvmBox.Text = custom.ExtraJvmArgs ?? string.Empty;
        GameArgsBox.Text = custom.ExtraGameArgs ?? string.Empty;

        var isCustomMemory = custom.MinMemory is not null || custom.MaxMemory is not null;
        MemoryCustom.IsChecked = isCustomMemory;
        MinMemoryBox.Text = (custom.MinMemory ?? effective.MinMemory).ToString();
        MaxMemoryBox.Text = (custom.MaxMemory ?? effective.MaxMemory).ToString();
        MinMemoryBox.IsEnabled = MaxMemoryBox.IsEnabled = isCustomMemory;
    }

    private void OnBackClick(object? sender, RoutedEventArgs e) => _back();

    private void OnMemoryCustomClick(object? sender, RoutedEventArgs e)
    {
        var on = MemoryCustom.IsChecked == true;
        MinMemoryBox.IsEnabled = on;
        MaxMemoryBox.IsEnabled = on;
    }

    private void OnSaveClick(object? sender, RoutedEventArgs e)
    {
        var useCustomMemory = MemoryCustom.IsChecked == true;
        var overrides = new PerVersionSettings
        {
            Isolated = IsolationCombo.SelectedIndex switch
            {
                1 => true,
                2 => false,
                _ => null,
            },
            WindowTitle = Trim(WindowTitleBox.Text),
            CustomInfo = Trim(CustomInfoBox.Text),
            ExtraJvmArgs = Trim(JvmBox.Text),
            ExtraGameArgs = Trim(GameArgsBox.Text),
            MinMemory = useCustomMemory ? ParseInt(MinMemoryBox.Text) : null,
            MaxMemory = useCustomMemory ? ParseInt(MaxMemoryBox.Text) : null,
            Icon = _session.Services.VersionSettings.Get(_version.Id).Icon,
        };

        if (overrides is { MinMemory: { } lo, MaxMemory: { } hi } && lo > hi)
        {
            (overrides.MinMemory, overrides.MaxMemory) = (hi, lo);
        }

        if (_session.Services.VersionSettings.Update(_version.Id, overrides))
        {
            Hint.Text = "已保存。";
            _setStatus($"已保存「{_version.Name}」的版本设置。");
            Load();
        }
        else
        {
            Hint.Text = "保存失败：配置目录可能不可写。";
        }
    }

    private static string? Trim(string? text)
    {
        var trimmed = (text ?? string.Empty).Trim();
        return trimmed.Length == 0 ? null : trimmed;
    }

    private static int? ParseInt(string? text)
        => int.TryParse((text ?? string.Empty).Trim(), out var value) && value > 0 ? value : null;
}
