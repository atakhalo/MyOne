using CommunityToolkit.Mvvm.ComponentModel;
using MyOne.Core.Models;
using MyOne.Desktop.Services;

namespace MyOne.Desktop.ViewModels;

public sealed record ThemeOption(string Value, string Label);

/// <summary>设置窗口 ViewModel（需求 5.10）。</summary>
public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly AppSettings _model;

    public SettingsViewModel(AppSettings settings, string dataDirectory)
    {
        _model = settings.Clone();
        DataDirectory = dataDirectory;

        HotKey = _model.HotKey;
        Theme = ThemeOptions.FirstOrDefault(option => option.Value == _model.Theme) ?? ThemeOptions[0];
        AutoStart = _model.AutoStart;
    }

    public string DataDirectory { get; }

    public IReadOnlyList<ThemeOption> ThemeOptions { get; } =
    [
        new("System", "跟随系统"),
        new("Light", "浅色"),
        new("Dark", "深色")
    ];

    [ObservableProperty]
    private string _hotKey = string.Empty;

    [ObservableProperty]
    private ThemeOption _theme;

    [ObservableProperty]
    private bool _autoStart;

    [ObservableProperty]
    private string _errorMessage = string.Empty;

    public AppSettings? BuildResult()
    {
        ErrorMessage = string.Empty;

        if (!HotKeyService.TryParseGesture(HotKey, out _, out _, out var gestureError))
        {
            ErrorMessage = $"热键无效：{gestureError}";
            return null;
        }

        var result = _model.Clone();
        result.HotKey = HotKey.Trim();
        result.Theme = Theme.Value;
        result.AutoStart = AutoStart;
        return result;
    }
}
