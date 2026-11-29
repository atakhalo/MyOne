using MyOne.Core.Models;
using CommunityToolkit.Mvvm.ComponentModel;

namespace MyOne.Desktop.ViewModels;

public sealed record StepTypeOption(StepType Value, string Label);

public sealed record SelectableItem(string Id, string Title);

/// <summary>说明步骤可以关联到的目标步骤；Id 为空表示独立说明。</summary>
public sealed record NoteTargetOption(string? Id, string Label);

/// <summary>流程步骤编辑器。</summary>
public sealed partial class WorkflowStepEditorViewModel : ObservableObject
{
    private readonly WorkflowStep _model;

    public WorkflowStepEditorViewModel(
        WorkflowStep step,
        IReadOnlyList<Item> items,
        IReadOnlyList<WorkflowStep> steps)
    {
        _model = step;
        Items = items.Select(item => new SelectableItem(item.Id, item.Title)).ToList();
        NoteTargets = BuildNoteTargets(step, steps);

        SelectedType = Types.FirstOrDefault(type => type.Value == step.Type) ?? Types[0];
        Title = step.Title ?? string.Empty;
        Content = step.Content ?? string.Empty;
        SelectedInterpreter = string.IsNullOrWhiteSpace(step.Interpreter) ? "powershell" : step.Interpreter;
        FilePath = step.FilePath ?? string.Empty;

        // 直接写字段：避免两个来源互相清空（引用条目 / 内嵌条目）。
        _selectedItem = Items.FirstOrDefault(item => item.Id == step.ItemId);
        _embeddedItem = step.EmbeddedItem?.Clone();
        _selectedNoteTarget = NoteTargets.FirstOrDefault(option => option.Id == step.NoteStepId) ?? NoteTargets[0];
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

    /// <summary>说明关联目标：第 0 项是「独立说明」，其余为流程中的其他步骤。</summary>
    public IReadOnlyList<NoteTargetOption> NoteTargets { get; }

    [ObservableProperty]
    private StepTypeOption _selectedType;

    [ObservableProperty]
    private string _title = string.Empty;

    [ObservableProperty]
    private string _content = string.Empty;

    [ObservableProperty]
    private SelectableItem? _selectedItem;

    [ObservableProperty]
    private Item? _embeddedItem;

    [ObservableProperty]
    private NoteTargetOption? _selectedNoteTarget;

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

    public bool HasEmbeddedItem => EmbeddedItem is not null;

    public string EmbeddedItemTitle => EmbeddedItem is null
        ? "未创建内嵌条目"
        : $"{EmbeddedItem.Title}（{DescribeAction(EmbeddedItem.Action.Type)}）";

    /// <summary>新建或编辑内嵌条目后由窗口写回。</summary>
    public void SetEmbeddedItem(Item? item) => EmbeddedItem = item;

    private static string DescribeAction(ActionType type) => type switch
    {
        ActionType.Executable => "程序",
        ActionType.Script => "脚本",
        ActionType.File => "文件",
        ActionType.Folder => "文件夹",
        ActionType.FolderSet => "文件夹合集",
        ActionType.Command => "命令",
        ActionType.CommandSet => "命令合集",
        ActionType.Url => "网址",
        _ => "动作"
    };

    private static IReadOnlyList<NoteTargetOption> BuildNoteTargets(
        WorkflowStep step,
        IReadOnlyList<WorkflowStep> steps)
    {
        var targets = new List<NoteTargetOption> { new(null, "独立说明（作为普通步骤）") };

        // 序号口径与流程视图一致：关联说明不占序号，其余步骤（含独立说明）按位置编号。
        var hostIds = new HashSet<string>(
            steps.Where(candidate => candidate.Type != StepType.Note).Select(candidate => candidate.Id),
            StringComparer.Ordinal);

        var ordinal = 0;

        foreach (var candidate in steps)
        {
            var attached = candidate.Type == StepType.Note &&
                           !string.IsNullOrWhiteSpace(candidate.NoteStepId) &&
                           hostIds.Contains(candidate.NoteStepId);

            if (attached)
            {
                continue;
            }

            ordinal++;

            // 说明不能关联说明，也不能关联自己。
            if (candidate.Type == StepType.Note || candidate.Id == step.Id)
            {
                continue;
            }

            var title = string.IsNullOrWhiteSpace(candidate.Title)
                ? candidate.Type switch
                {
                    StepType.Item => "调用条目",
                    StepType.Script => "脚本",
                    StepType.ScriptFile => "脚本文件",
                    StepType.TextFile => "文本文件",
                    _ => "步骤"
                }
                : candidate.Title;

            targets.Add(new NoteTargetOption(candidate.Id, $"步骤 {ordinal} · {title}"));
        }

        return targets;
    }

    partial void OnSelectedTypeChanged(StepTypeOption value)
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

    partial void OnSelectedItemChanged(SelectableItem? value)
    {
        if (value is not null)
        {
            EmbeddedItem = null;
        }
    }

    partial void OnEmbeddedItemChanged(Item? value)
    {
        OnPropertyChanged(nameof(HasEmbeddedItem));
        OnPropertyChanged(nameof(EmbeddedItemTitle));

        if (value is not null)
        {
            SelectedItem = null;
        }
    }

    public WorkflowStep? BuildResult()
    {
        ErrorMessage = string.Empty;

        if (IsItem && SelectedItem is null && EmbeddedItem is null)
        {
            ErrorMessage = "请选择一个要调用的条目，或创建流程内嵌条目。";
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
            EmbeddedItem = IsItem ? EmbeddedItem?.Clone() : null,
            NoteStepId = IsNote ? SelectedNoteTarget?.Id : null,
            Content = ShowContent ? Content : null,
            Interpreter = IsScript ? SelectedInterpreter : null,
            FilePath = IsFileStep ? FilePath.Trim() : null,
            Status = _model.Status,
            Collapsed = _model.Collapsed,
            CompletedAt = _model.CompletedAt
        };
    }
}
