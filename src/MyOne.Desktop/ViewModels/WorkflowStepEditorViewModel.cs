using MyOne.Core.Models;
using CommunityToolkit.Mvvm.ComponentModel;

namespace MyOne.Desktop.ViewModels;

public sealed record StepTypeOption(StepType Value, string Label);

public sealed record SelectableItem(string Id, string Title);

/// <summary>流程步骤编辑器。</summary>
public sealed partial class WorkflowStepEditorViewModel : ObservableObject
{
    private readonly WorkflowStep _model;

    public WorkflowStepEditorViewModel(WorkflowStep step, IReadOnlyList<Item> items)
    {
        _model = step;
        Items = items.Select(item => new SelectableItem(item.Id, item.Title)).ToList();

        SelectedType = Types.FirstOrDefault(type => type.Value == step.Type) ?? Types[0];
        Title = step.Title ?? string.Empty;
        Content = step.Content ?? string.Empty;
        SelectedItem = Items.FirstOrDefault(item => item.Id == step.ItemId);
        SelectedInterpreter = string.IsNullOrWhiteSpace(step.Interpreter) ? "powershell" : step.Interpreter;
        FilePath = step.FilePath ?? string.Empty;
    }

    public IReadOnlyList<StepTypeOption> Types { get; } =
    [
        new(StepType.Item, "调用条目"),
        new(StepType.Note, "说明 / 注释"),
        new(StepType.Script, "内嵌脚本"),
        new(StepType.ScriptFile, "脚本文件（.ps1 / .bat）"),
        new(StepType.TextFile, "文本文件")
    ];

    public IReadOnlyList<SelectableItem> Items { get; }

    public IReadOnlyList<string> Interpreters { get; } = ["powershell", "cmd"];

    [ObservableProperty]
    private StepTypeOption _selectedType;

    [ObservableProperty]
    private string _title = string.Empty;

    [ObservableProperty]
    private string _content = string.Empty;

    [ObservableProperty]
    private SelectableItem? _selectedItem;

    [ObservableProperty]
    private string _selectedInterpreter = "powershell";

    [ObservableProperty]
    private string _filePath = string.Empty;

    [ObservableProperty]
    private string _errorMessage = string.Empty;

    private StepType CurrentType => SelectedType?.Value ?? StepType.Item;

    public bool IsItem => CurrentType == StepType.Item;

    public bool IsNote => CurrentType == StepType.Note;

    public bool IsScript => CurrentType == StepType.Script;

    public bool IsScriptFile => CurrentType == StepType.ScriptFile;

    public bool IsTextFile => CurrentType == StepType.TextFile;

    public bool IsFileStep => IsTextFile || IsScriptFile;

    public bool ShowContent => IsNote || IsScript;

    public string ContentLabel => IsNote ? "说明内容" : "脚本内容";

    public string FileLabel => IsScriptFile ? "脚本文件路径" : "文本文件路径";

    partial void OnSelectedTypeChanged(StepTypeOption? value)
    {
        OnPropertyChanged(nameof(IsItem));
        OnPropertyChanged(nameof(IsNote));
        OnPropertyChanged(nameof(IsScript));
        OnPropertyChanged(nameof(IsScriptFile));
        OnPropertyChanged(nameof(IsTextFile));
        OnPropertyChanged(nameof(IsFileStep));
        OnPropertyChanged(nameof(ShowContent));
        OnPropertyChanged(nameof(ContentLabel));
        OnPropertyChanged(nameof(FileLabel));
    }

    public WorkflowStep? BuildResult()
    {
        ErrorMessage = string.Empty;

        if (IsItem && SelectedItem is null)
        {
            ErrorMessage = "请选择一个要调用的条目。";
            return null;
        }

        if (IsScript && string.IsNullOrWhiteSpace(Content))
        {
            ErrorMessage = "请填写脚本内容。";
            return null;
        }

        if (IsFileStep && string.IsNullOrWhiteSpace(FilePath))
        {
            ErrorMessage = "请选择文件。";
            return null;
        }

        return new WorkflowStep
        {
            Id = _model.Id,
            Type = CurrentType,
            Title = string.IsNullOrWhiteSpace(Title) ? null : Title.Trim(),
            ItemId = IsItem ? SelectedItem?.Id : null,
            Content = ShowContent ? Content : null,
            Interpreter = IsScript ? SelectedInterpreter : null,
            FilePath = IsFileStep ? FilePath.Trim() : null,
            Status = _model.Status,
            Collapsed = _model.Collapsed,
            CompletedAt = _model.CompletedAt
        };
    }
}
