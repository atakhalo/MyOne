using System.Collections.ObjectModel;
using System.Text;
using Avalonia.Media;
using MyOne.Core;
using MyOne.Core.Models;
using MyOne.Core.Storage;
using MyOne.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace MyOne.Desktop.ViewModels;

/// <summary>
/// 流程中的一步（需求 5.8）。文本与脚本步骤支持内嵌编辑；
/// 说明步骤可以关联到某个步骤（显示在该步骤卡片内），也可以独立成块。
/// </summary>
public sealed partial class WorkflowStepViewModel : ObservableObject
{
    private readonly MainWindowViewModel _owner;
    private readonly WorkflowViewModel _workflow;
    private readonly int _ordinal;
    private bool _hostMissing;
    private string _editorText = string.Empty;
    private bool _editorLoaded;
    private Encoding? _fileEncoding;
    private bool _fileHasBom;

    /// <param name="ordinal">在流程中显示的序号（关联说明不是独立步骤，传 0）。</param>
    public WorkflowStepViewModel(
        WorkflowStep model,
        WorkflowViewModel workflow,
        MainWindowViewModel owner,
        int ordinal)
    {
        Model = model;
        _workflow = workflow;
        _owner = owner;
        _ordinal = ordinal;
        _isDetailsExpanded = !model.Collapsed;
    }

    public WorkflowStep Model { get; }

    public string Id => Model.Id;

    /// <summary>关联到本步骤的说明（说明步骤挂在宿主卡片内渲染）。</summary>
    public ObservableCollection<WorkflowStepViewModel> AttachedNotes { get; } = [];

    public bool HasAttachedNotes => AttachedNotes.Count > 0;

    /// <summary>序号：关联说明不占序号，其余步骤（含独立说明）都按位置编号。</summary>
    public string IndexText => _ordinal.ToString();

    public string Title => string.IsNullOrWhiteSpace(Model.Title)
        ? Model.Type switch
        {
            StepType.Item => "调用条目",
            StepType.Note => "说明",
            StepType.Script => "脚本",
            StepType.ScriptFile => "脚本文件",
            StepType.TextFile => "文本文件",
            _ => "步骤"
        }
        : Model.Title;

    public string Subtitle => Model.Type switch
    {
        StepType.Item => IsEmbeddedItem
            ? $"内嵌条目 · {EmbeddedItemTitle}"
            : $"调用条目 · {_owner.GetItemTitle(Model.ItemId)}",
        StepType.Note => "说明 · 不执行动作",
        StepType.Script => $"内嵌脚本 · {Model.Interpreter ?? "powershell"}",
        StepType.ScriptFile => $"脚本文件 · {Path.GetFileName(Model.FilePath ?? string.Empty)}",
        StepType.TextFile => $"文本文件 · {Path.GetFileName(Model.FilePath ?? string.Empty)}",
        _ => string.Empty
    };

    public bool CanRun => Model.Type is StepType.Item or StepType.Script or StepType.ScriptFile;

    public bool IsEditable =>
        Model.Type is StepType.Note or StepType.Script or StepType.ScriptFile or StepType.TextFile;

    public bool IsFileBacked => Model.Type is StepType.ScriptFile or StepType.TextFile;

    public bool IsCompleted
    {
        get => Model.Status == StepStatus.Done;
        set => SetStatus(value ? StepStatus.Done : StepStatus.Pending);
    }

    /// <summary>当前步骤（第一个待执行），由 WorkflowViewModel 统一刷新。</summary>
    [ObservableProperty]
    private bool _isCurrent;

    public bool IsDone => Model.Status == StepStatus.Done;

    public bool IsFailed => Model.Status == StepStatus.Failed;

    public bool IsNote => Model.Type == StepType.Note;

    /// <summary>关联到某个步骤的说明：渲染在宿主步骤卡片内。</summary>
    public bool IsAttachedNote => !string.IsNullOrWhiteSpace(Model.NoteStepId) && !_hostMissing;

    public bool IsEmbed => IsEditable && !IsNote;

    /// <summary>是否引用条目列表中的条目（否则可能使用内嵌条目）。</summary>
    public bool HasReferencedItem => !string.IsNullOrWhiteSpace(Model.ItemId);

    /// <summary>条目步骤是否为流程内嵌条目（不进入条目列表）。</summary>
    public bool IsEmbeddedItem => Model.Type == StepType.Item && !HasReferencedItem && Model.EmbeddedItem is not null;

    public string EmbeddedItemTitle => Model.EmbeddedItem?.Title is { Length: > 0 } title ? title : "未命名内嵌条目";

    public string StatusGlyph => IsDone ? "✓" : IsFailed ? "✕" : IndexText;

    /// <summary>是否为列表中的最后一项（由 WorkflowViewModel 设置，隐藏尾部连通线）。</summary>
    [ObservableProperty]
    private bool _isLast;

    /// <summary>是否可以上移 / 下移（首末项禁用按钮；跳过跟随宿主渲染的关联说明）。</summary>
    public bool CanMoveUp => _workflow.CanMove(Id, -1);

    public bool CanMoveDown => _workflow.CanMove(Id, 1);

    public bool ShowRail => !IsLast;

    public string RunLabel => IsDone ? "重跑" : "运行";

    public string CompleteLabel => IsDone ? "撤销" : "标记完成";

    /// <summary>内嵌条目用条目自己的内置图标（或按动作类型推断），其余按步骤类型。</summary>
    public Geometry? StepIcon => Model.Type == StepType.Item && IsEmbeddedItem && Model.EmbeddedItem is { } embedded
        ? BuiltinIcons.Get(embedded.BuiltinIcon ?? BuiltinIcons.ForAction(embedded.Action.Type))
        : BuiltinIcons.Get(Model.Type switch
        {
            StepType.Item => "play",
            StepType.Note => "note",
            StepType.Script => "terminal",
            StepType.ScriptFile => "file",
            StepType.TextFile => "file",
            _ => "grid"
        });

    [ObservableProperty]
    private string _output = string.Empty;

    [ObservableProperty]
    private bool _isRunning;

    /// <summary>详情区（内嵌编辑区 / 关联说明 / 输出）是否展开；折叠状态写回模型。</summary>
    [ObservableProperty]
    private bool _isDetailsExpanded = true;

    [ObservableProperty]
    private bool _isEditorDirty;

    [ObservableProperty]
    private string? _editorHint;

    partial void OnIsDetailsExpandedChanged(bool value)
    {
        Model.Collapsed = !value;
        _owner.SaveWorkflows();
        OnPropertyChanged(nameof(ShowDetails));
        OnPropertyChanged(nameof(ExpandGlyphVisible));
        OnPropertyChanged(nameof(CollapseGlyphVisible));
    }

    /// <summary>说明步骤的正文也在详情区里，随卡片折叠。</summary>
    public bool HasDetails => IsNote || IsEmbed || HasBody || HasAttachedNotes;

    public bool ShowDetails => HasDetails && IsDetailsExpanded;

    /// <summary>只有非说明步骤可以挂关联说明。</summary>
    public bool CanHostNote => !IsNote && !IsAttachedNote;

    public bool ExpandGlyphVisible => !IsDetailsExpanded;

    public bool CollapseGlyphVisible => IsDetailsExpanded;

    public string BodyText => Output;

    public bool HasBody => !string.IsNullOrWhiteSpace(Output);

    /// <summary>可在资源管理器中定位的路径：嵌入文件用文件本身，条目步骤用条目动作目标。</summary>
    public string? LocatePath => Model.Type switch
    {
        StepType.ScriptFile or StepType.TextFile =>
            string.IsNullOrWhiteSpace(Model.FilePath) ? null : Model.FilePath,
        StepType.Item => ResolveItemTarget(),
        _ => null
    };

    /// <summary>是否显示「打开所在目录」：与条目右键菜单的支持范围一致（程序 / 脚本 / 文件）。</summary>
    public bool CanOpenFolder => !string.IsNullOrWhiteSpace(LocatePath);

    public string StatusText => Model.Status switch
    {
        StepStatus.Running => "运行中…",
        StepStatus.Done => "已完成",
        StepStatus.Failed => "失败",
        StepStatus.Skipped => "已跳过",
        _ => "待执行"
    };

    /// <summary>内嵌编辑器文本；文件步骤在保存时写回文件。</summary>
    public string EditorText
    {
        get => _editorText;
        set
        {
            if (SetProperty(ref _editorText, value) && _editorLoaded)
            {
                IsEditorDirty = true;
            }
        }
    }

    private string? ResolveItemTarget()
    {
        var item = _owner.ResolveStepItem(Model);

        if (item is null ||
            item.Action.Type is not (ActionType.Executable or ActionType.Script or ActionType.File))
        {
            return null;
        }

        var target = item.Action.Target?.Trim().Trim('"');
        return string.IsNullOrWhiteSpace(target) ? null : target;
    }

    public void LoadEditor()
    {
        if (!IsEditable)
        {
            return;
        }

        _editorLoaded = false;

        if (!IsFileBacked)
        {
            EditorText = Model.Content ?? string.Empty;
            EditorHint = null;
        }
        else
        {
            var path = Model.FilePath;

            if (string.IsNullOrWhiteSpace(path))
            {
                EditorText = string.Empty;
                EditorHint = "未设置文件路径";
            }
            else if (!File.Exists(path))
            {
                EditorText = string.Empty;
                EditorHint = $"文件不存在：{path}";
            }
            else
            {
                try
                {
                    var file = TextFileCodec.Read(path);
                    _fileEncoding = file.Encoding;
                    _fileHasBom = file.HasBom;
                    EditorText = file.Text;
                    EditorHint = path;
                }
                catch (Exception ex)
                {
                    EditorText = string.Empty;
                    EditorHint = $"读取失败：{ex.Message}";
                    Diag.Log($"读取流程文件失败：{ex.Message}");
                }
            }
        }

        _editorLoaded = true;
        IsEditorDirty = false;
    }

    public void SaveEditor()
    {
        if (!IsEditable)
        {
            return;
        }

        try
        {
            if (IsFileBacked)
            {
                var path = Model.FilePath;

                if (string.IsNullOrWhiteSpace(path))
                {
                    EditorHint = "未设置文件路径";
                    return;
                }

                TextFileCodec.Write(path, EditorText, _fileEncoding, _fileHasBom);
                EditorHint = path;
            }
            else
            {
                Model.Content = EditorText;
                _owner.SaveWorkflows();
            }

            IsEditorDirty = false;
        }
        catch (Exception ex)
        {
            EditorHint = $"保存失败：{ex.Message}";
            Diag.Log($"保存流程文件失败：{ex.Message}");
        }
    }

    public void SetStatus(StepStatus status)
    {
        Model.Status = status;
        Model.CompletedAt = status == StepStatus.Done ? DateTimeOffset.Now : null;
        _owner.SaveWorkflows();
        RefreshStatus();
        _workflow.NotifyProgress();
    }

    public void AppendOutput(string line)
    {
        Output = string.IsNullOrEmpty(Output) ? line : Output + Environment.NewLine + line;
    }

    public void ClearOutput() => Output = string.Empty;

    /// <summary>宿步骤不存在时，关联说明退化为独立说明块显示。</summary>
    public void MarkHostMissing()
    {
        if (_hostMissing)
        {
            return;
        }

        _hostMissing = true;
        RefreshStatus();
    }

    /// <summary>展开详情：运行步骤、添加说明后调用。</summary>
    public void ExpandDetails() => IsDetailsExpanded = true;

    /// <summary>关联说明集合变化后刷新卡片（由 WorkflowViewModel 调用）。</summary>
    public void RefreshAttachment()
    {
        OnPropertyChanged(nameof(HasAttachedNotes));
        OnPropertyChanged(nameof(HasDetails));
        OnPropertyChanged(nameof(ShowDetails));
    }

    public void RefreshStatus()
    {
        OnPropertyChanged(nameof(IsCompleted));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(CanRun));
        OnPropertyChanged(nameof(Subtitle));
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(IsEditable));
        OnPropertyChanged(nameof(IsFileBacked));
        OnPropertyChanged(nameof(BodyText));
        OnPropertyChanged(nameof(HasBody));
        OnPropertyChanged(nameof(IsDone));
        OnPropertyChanged(nameof(IsFailed));
        OnPropertyChanged(nameof(IsNote));
        OnPropertyChanged(nameof(IsAttachedNote));
        OnPropertyChanged(nameof(IsEmbed));
        OnPropertyChanged(nameof(IsEmbeddedItem));
        OnPropertyChanged(nameof(EmbeddedItemTitle));
        OnPropertyChanged(nameof(HasReferencedItem));
        OnPropertyChanged(nameof(HasDetails));
        OnPropertyChanged(nameof(ShowDetails));
        OnPropertyChanged(nameof(CanHostNote));
        OnPropertyChanged(nameof(ExpandGlyphVisible));
        OnPropertyChanged(nameof(CollapseGlyphVisible));
        OnPropertyChanged(nameof(CanOpenFolder));
        OnPropertyChanged(nameof(LocatePath));
        OnPropertyChanged(nameof(StatusGlyph));
        OnPropertyChanged(nameof(RunLabel));
        OnPropertyChanged(nameof(CompleteLabel));
        OnPropertyChanged(nameof(StepIcon));
        OnPropertyChanged(nameof(ShowRail));
        OnPropertyChanged(nameof(IndexText));
    }

    partial void OnOutputChanged(string value)
    {
        OnPropertyChanged(nameof(BodyText));
        OnPropertyChanged(nameof(HasBody));
        OnPropertyChanged(nameof(HasDetails));
        OnPropertyChanged(nameof(ShowDetails));
    }

    [RelayCommand]
    private Task RunAsync() => _owner.RunStepAsync(this);

    [RelayCommand]
    private void ToggleComplete() => SetStatus(IsDone ? StepStatus.Pending : StepStatus.Done);

    [RelayCommand]
    private void ReloadEditor() => LoadEditor();

    [RelayCommand]
    private void ToggleExpand() => IsDetailsExpanded = !IsDetailsExpanded;

    [RelayCommand]
    private void Edit() => _owner.EditStep(this);

    [RelayCommand]
    private void Delete() => _owner.DeleteStep(this);

    [RelayCommand]
    private void MoveUp() => _owner.MoveStep(this, -1);

    [RelayCommand]
    private void MoveDown() => _owner.MoveStep(this, 1);

    /// <summary>在本步骤下添加一条关联说明（不弹对话框，直接内联编辑）。</summary>
    [RelayCommand]
    private void AddNote() => _owner.AddAttachedNote(this);

    /// <summary>在资源管理器中定位文件 / 条目目标。</summary>
    [RelayCommand]
    private void OpenFolder() => _owner.OpenStepFolder(this);
}
