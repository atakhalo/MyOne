using Avalonia.Media;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MyOne.Core.Models;
using MyOne.Desktop.Services;

namespace MyOne.Desktop.ViewModels;

public sealed record ActionTypeOption(ActionType Value, string Label, string ShortLabel);

public sealed record UrlModeOption(UrlOpenMode Value, string Label);

/// <summary>条目编辑器 ViewModel（需求 5.5 / 5.6）。</summary>
public sealed partial class ItemEditorViewModel : ObservableObject
{
    private readonly Item _model;

    public ItemEditorViewModel(Item item, bool isNew)
    {
        _model = item.Clone();
        IsNew = isNew;
        IsTypeExpanded = isNew;

        Title = _model.Title;
        TagsText = string.Join(", ", _model.Tags);
        Note = _model.Note ?? string.Empty;
        IconPath = _model.IconPath ?? string.Empty;
        BuiltinIcon = string.IsNullOrWhiteSpace(_model.BuiltinIcon) ? AutoIconLabel : _model.BuiltinIcon;

        var action = _model.Action;
        Target = action.Target ?? string.Empty;
        Arguments = action.Arguments;
        WorkingDirectory = action.WorkingDirectory ?? string.Empty;
        Interpreter = action.Interpreter ?? string.Empty;
        OpenWith = action.OpenWith ?? string.Empty;
        PathsText = string.Join(Environment.NewLine, action.Paths);
        CommandsText = string.Join(
            Environment.NewLine,
            action.Commands.Select(command => $"{command.Executable}|{command.Arguments}".TrimEnd('|')));
        Browser = action.Browser ?? string.Empty;
        ProfileDirectory = action.ProfileDirectory ?? string.Empty;
        TimeoutText = action.TimeoutSeconds.ToString();
        EncodingName = string.IsNullOrWhiteSpace(action.Encoding) ? "auto" : action.Encoding;
        RunAsAdmin = action.RunAsAdmin;

        SelectedUrlMode = UrlModes.FirstOrDefault(mode => mode.Value == action.UrlMode) ?? UrlModes[0];
        SelectedType = Types.FirstOrDefault(type => type.Value == action.Type) ?? Types[0];
        RefreshPreview();
    }

    private void RefreshPreview()
    {
        PreviewBitmap = IconService.TryLoadCustom(IconPath);
        OnPropertyChanged(nameof(PreviewIcon));
        OnPropertyChanged(nameof(HasPreviewIcon));
    }

    partial void OnIconPathChanged(string value) => RefreshPreview();

    partial void OnBuiltinIconChanged(string value)
    {
        OnPropertyChanged(nameof(PreviewIcon));
        OnPropertyChanged(nameof(HasPreviewIcon));
    }

    public const string AutoIconLabel = "(自动)";

    public bool IsNew { get; }

    public string HeaderText => IsNew ? "新建条目" : "编辑条目";

    public string CreatedText => _model.CreatedAt.ToString("yyyy-MM-dd HH:mm");

    public string UpdatedText => _model.UpdatedAt.ToString("yyyy-MM-dd HH:mm");

    [ObservableProperty]
    private bool _isTypeExpanded;

    public bool ShowTypeGrid => IsNew || IsTypeExpanded;

    public bool ShowTypeSummary => !ShowTypeGrid;

    partial void OnIsTypeExpandedChanged(bool value)
    {
        OnPropertyChanged(nameof(ShowTypeGrid));
        OnPropertyChanged(nameof(ShowTypeSummary));
    }

    [RelayCommand]
    private void ToggleType() => IsTypeExpanded = !IsTypeExpanded;

    public IReadOnlyList<ActionTypeOption> Types { get; } =
    [
        new(ActionType.Executable, "运行程序（exe）", "程序"),
        new(ActionType.Script, "运行脚本（bat / ps1 / py）", "脚本"),
        new(ActionType.File, "打开文件", "文件"),
        new(ActionType.Folder, "打开文件夹", "文件夹"),
        new(ActionType.FolderSet, "打开多个文件夹", "多文件夹"),
        new(ActionType.Command, "执行命令", "命令"),
        new(ActionType.CommandSet, "执行命令合集", "命令集"),
        new(ActionType.Url, "打开网址", "网址")
    ];

    public IReadOnlyList<UrlModeOption> UrlModes { get; } =
    [
        new(UrlOpenMode.Default, "复用现有浏览器"),
        new(UrlOpenMode.NewWindow, "新窗口"),
        new(UrlOpenMode.IsolatedProfile, "独立实例（独立数据目录）")
    ];

    public IReadOnlyList<string> IconOptions { get; } = [AutoIconLabel, .. BuiltinIcons.Names];

    public IReadOnlyList<string> EncodingOptions { get; } = ["auto", "utf-8", "gbk"];

    private Bitmap? _previewBitmap;

    public Bitmap? PreviewBitmap
    {
        get => _previewBitmap;
        private set
        {
            if (SetProperty(ref _previewBitmap, value))
            {
                OnPropertyChanged(nameof(HasPreviewBitmap));
                OnPropertyChanged(nameof(HasPreviewIcon));
            }
        }
    }

    public bool HasPreviewBitmap => _previewBitmap is not null;

    public Geometry? PreviewIcon =>
        BuiltinIcons.Get(BuiltinIcon == AutoIconLabel ? BuiltinIcons.ForAction(CurrentType) : BuiltinIcon);

    public bool HasPreviewIcon => !HasPreviewBitmap && PreviewIcon is not null;

    [ObservableProperty]
    private string _title = string.Empty;

    [ObservableProperty]
    private string _tagsText = string.Empty;

    [ObservableProperty]
    private string _note = string.Empty;

    [ObservableProperty]
    private string _iconPath = string.Empty;

    [ObservableProperty]
    private string _builtinIcon = AutoIconLabel;

    [ObservableProperty]
    private ActionTypeOption? _selectedType;

    [ObservableProperty]
    private string _target = string.Empty;

    [ObservableProperty]
    private string _arguments = string.Empty;

    [ObservableProperty]
    private string _workingDirectory = string.Empty;

    [ObservableProperty]
    private string _interpreter = string.Empty;

    [ObservableProperty]
    private string _openWith = string.Empty;

    [ObservableProperty]
    private string _pathsText = string.Empty;

    [ObservableProperty]
    private string _commandsText = string.Empty;

    [ObservableProperty]
    private UrlModeOption? _selectedUrlMode;

    [ObservableProperty]
    private string _browser = string.Empty;

    [ObservableProperty]
    private string _profileDirectory = string.Empty;

    [ObservableProperty]
    private string _timeoutText = "0";

    [ObservableProperty]
    private string _encodingName = "auto";

    [ObservableProperty]
    private bool _runAsAdmin;

    [ObservableProperty]
    private string _errorMessage = string.Empty;

    private ActionType CurrentType => SelectedType?.Value ?? ActionType.Executable;

    public bool IsExecutable => CurrentType == ActionType.Executable;

    public bool IsScript => CurrentType == ActionType.Script;

    public bool IsFile => CurrentType == ActionType.File;

    public bool IsFolder => CurrentType == ActionType.Folder;

    public bool IsFolderSet => CurrentType == ActionType.FolderSet;

    public bool IsCommand => CurrentType == ActionType.Command;

    public bool IsCommandSet => CurrentType == ActionType.CommandSet;

    public bool IsUrl => CurrentType == ActionType.Url;

    public bool ShowTarget => !IsFolderSet && !IsCommandSet;

    public bool ShowBrowseTarget => !IsUrl && !IsFolderSet && !IsCommandSet;

    public bool ShowArguments => IsExecutable || IsScript || IsCommand;

    public bool ShowWorkingDirectory => IsExecutable || IsScript || IsCommand;

    public bool ShowInterpreter => IsScript;

    public bool ShowOpenWith => IsFile;

    public bool ShowPaths => IsFolderSet;

    public bool ShowCommands => IsCommandSet;

    public bool ShowUrlOptions => IsUrl;

    public bool ShowBrowser => IsUrl && SelectedUrlMode?.Value != UrlOpenMode.Default;

    public bool ShowProfile => IsUrl && SelectedUrlMode?.Value == UrlOpenMode.IsolatedProfile;

    public bool ShowScriptOptions => IsScript;

    public bool ShowRunAsAdmin => IsExecutable || IsCommand;

    public string TargetLabel => CurrentType switch
    {
        ActionType.Executable => "程序路径或命令",
        ActionType.Script => "脚本路径",
        ActionType.File => "文件路径",
        ActionType.Folder => "文件夹路径",
        ActionType.Command => "命令（exe 或可执行文件）",
        ActionType.Url => "网址（http / https）",
        _ => "目标"
    };

    partial void OnSelectedTypeChanged(ActionTypeOption? value)
    {
        foreach (var property in new[]
                 {
                     nameof(IsExecutable), nameof(IsScript), nameof(IsFile), nameof(IsFolder),
                     nameof(IsFolderSet), nameof(IsCommand), nameof(IsCommandSet), nameof(IsUrl),
                     nameof(ShowTarget), nameof(ShowBrowseTarget), nameof(ShowArguments),
                     nameof(ShowWorkingDirectory), nameof(ShowInterpreter), nameof(ShowOpenWith),
                     nameof(ShowPaths), nameof(ShowCommands), nameof(ShowUrlOptions),
                     nameof(ShowBrowser), nameof(ShowProfile), nameof(ShowScriptOptions),
                     nameof(ShowRunAsAdmin), nameof(TargetLabel)
                 })
        {
            OnPropertyChanged(property);
        }

        OnPropertyChanged(nameof(PreviewIcon));
        OnPropertyChanged(nameof(HasPreviewIcon));

        if (!IsNew && IsTypeExpanded)
        {
            IsTypeExpanded = false;
        }
    }

    partial void OnSelectedUrlModeChanged(UrlModeOption? value)
    {
        OnPropertyChanged(nameof(ShowBrowser));
        OnPropertyChanged(nameof(ShowProfile));
    }

    /// <summary>校验并生成结果；失败时返回 null 并设置 ErrorMessage。</summary>
    public Item? BuildResult()
    {
        ErrorMessage = string.Empty;

        if (string.IsNullOrWhiteSpace(Title))
        {
            ErrorMessage = "请填写标题。";
            return null;
        }

        if (ShowTarget && string.IsNullOrWhiteSpace(Target))
        {
            ErrorMessage = IsUrl ? "请填写网址。" : "请填写目标路径。";
            return null;
        }

        if (IsUrl)
        {
            if (!Uri.TryCreate(Target.Trim(), UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                ErrorMessage = "网址必须以 http:// 或 https:// 开头。";
                return null;
            }
        }

        if (IsFolderSet && string.IsNullOrWhiteSpace(PathsText))
        {
            ErrorMessage = "请至少填写一个文件夹路径。";
            return null;
        }

        if (IsCommandSet && string.IsNullOrWhiteSpace(CommandsText))
        {
            ErrorMessage = "请至少填写一条命令，格式：可执行文件|参数。";
            return null;
        }

        if (ShowBrowser && string.IsNullOrWhiteSpace(Browser))
        {
            ErrorMessage = "新窗口或独立实例需要指定浏览器可执行文件。";
            return null;
        }

        var result = _model.Clone();
        result.Title = Title.Trim();
        result.IconPath = NullIfEmpty(IconPath);
        result.BuiltinIcon = BuiltinIcon == AutoIconLabel ? null : NullIfEmpty(BuiltinIcon);
        result.Note = NullIfEmpty(Note);
        result.Tags = TagsText
            .Split([',', '，', ';', '；'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        result.UpdatedAt = DateTimeOffset.Now;

        result.Action = new ActionDefinition
        {
            Type = CurrentType,
            Target = ShowTarget ? NullIfEmpty(Target) : null,
            Arguments = ShowArguments ? Arguments : string.Empty,
            WorkingDirectory = ShowWorkingDirectory ? NullIfEmpty(WorkingDirectory) : null,
            Interpreter = ShowInterpreter ? NullIfEmpty(Interpreter) : null,
            OpenWith = ShowOpenWith ? NullIfEmpty(OpenWith) : null,
            Paths = IsFolderSet
                ? PathsText
                    .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .ToList()
                : [],
            Commands = IsCommandSet ? ParseCommands(CommandsText) : [],
            UrlMode = SelectedUrlMode?.Value ?? UrlOpenMode.Default,
            Browser = ShowBrowser ? NullIfEmpty(Browser) : null,
            ProfileDirectory = ShowProfile ? NullIfEmpty(ProfileDirectory) : null,
            TimeoutSeconds = int.TryParse(TimeoutText, out var timeout) ? Math.Max(0, timeout) : 0,
            Encoding = ShowScriptOptions ? EncodingName : "auto",
            RunAsAdmin = ShowRunAsAdmin && RunAsAdmin
        };

        return result;
    }

    private static List<CommandSpec> ParseCommands(string text) =>
        text
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(line =>
            {
                var separator = line.IndexOf('|');
                return separator < 0
                    ? new CommandSpec { Executable = line, Arguments = string.Empty }
                    : new CommandSpec
                    {
                        Executable = line[..separator].Trim(),
                        Arguments = line[(separator + 1)..].Trim()
                    };
            })
            .Where(command => !string.IsNullOrWhiteSpace(command.Executable))
            .ToList();

    private static string? NullIfEmpty(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
