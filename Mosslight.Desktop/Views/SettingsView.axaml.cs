using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Mosslight.Core.Localization;
using Mosslight.Core.Services.Engine;

namespace Mosslight.Desktop.Views;

public partial class SettingsView : UserControl
{
    private readonly Session _session;
    private readonly Action _back;
    private readonly Action<string> _setStatus;
    private readonly List<string> _languages = new();

    public SettingsView(Session session, Action back, Action<string> setStatus)
    {
        _session = session;
        _back = back;
        _setStatus = setStatus;
        InitializeComponent();
        FillLanguages();
        FillSources();
        LoadValues();
    }

    private void FillLanguages()
    {
        foreach (var code in Localizer.AvailableLanguages())
        {
            _languages.Add(code);
            LanguageCombo.Items.Add($"{Localizer.LanguageName(code)}（{code}）");
        }
    }

    private void FillSources()
    {
        SourceCombo.Items.Add("自动（镜像优先，官方兜底）");
        SourceCombo.Items.Add("只用官方源");
        SourceCombo.Items.Add("只用 BMCLAPI");
        SourceCombo.Items.Add("双流并发（官方 + BMCLAPI）");
    }

    private void LoadValues()
    {
        var settings = _session.Settings;
        DirBox.Text = settings.MinecraftDir;
        MinMemoryBox.Text = settings.MinMemory.ToString();
        MaxMemoryBox.Text = settings.MaxMemory.ToString();
        ThreadsBox.Text = settings.DownloadThreads.ToString();
        SourceCombo.SelectedIndex = (int)settings.DownloadSource;

        var index = _languages.FindIndex(c => string.Equals(c, settings.Language, StringComparison.OrdinalIgnoreCase));
        if (index < 0)
        {
            index = _languages.FindIndex(c => string.Equals(c,
                Localizer.ResolveLanguage(settings), StringComparison.OrdinalIgnoreCase));
        }

        LanguageCombo.SelectedIndex = index >= 0 ? index : 0;
    }

    private async void OnBrowseClick(object? sender, RoutedEventArgs e)
    {
        var storage = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (storage is null)
        {
            return;
        }

        var folders = await storage.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "选择游戏目录（.minecraft）",
            AllowMultiple = false,
        });

        var path = folders.FirstOrDefault()?.TryGetLocalPath();
        if (!string.IsNullOrWhiteSpace(path))
        {
            DirBox.Text = path;
        }
    }

    private void OnSaveClick(object? sender, RoutedEventArgs e)
    {
        var settings = _session.Settings;

        var dir = (DirBox.Text ?? string.Empty).Trim();
        if (dir.Length > 0)
        {
            settings.MinecraftDir = dir;
        }

        if (int.TryParse((MinMemoryBox.Text ?? string.Empty).Trim(), out var min) && min > 0)
        {
            settings.MinMemory = min;
        }

        if (int.TryParse((MaxMemoryBox.Text ?? string.Empty).Trim(), out var max) && max > 0)
        {
            settings.MaxMemory = Math.Max(max, settings.MinMemory);
        }

        if (int.TryParse((ThreadsBox.Text ?? string.Empty).Trim(), out var threads) && threads > 0)
        {
            settings.DownloadThreads = threads;
        }

        if (SourceCombo.SelectedIndex >= 0)
        {
            settings.DownloadSource = (DownloadSourceMode)SourceCombo.SelectedIndex;
        }

        if (LanguageCombo.SelectedIndex >= 0 && LanguageCombo.SelectedIndex < _languages.Count)
        {
            var code = _languages[LanguageCombo.SelectedIndex];
            settings.Language = code;
            Localizer.SetLanguage(code);
        }

        Hint.Text = "已保存。语言切换会立即生效（少数文案要重开窗口）。";
        _setStatus("设置已保存。");
    }

    private void OnBackClick(object? sender, RoutedEventArgs e) => _back();
}
