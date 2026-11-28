using System.Text;
using Avalonia.Media;
using MyOne.Core;
using MyOne.Core.Models;
using MyOne.Core.Storage;
using MyOne.Desktop.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace MyOne.Desktop.ViewModels;

/// <summary>流程中的一步（需求 5.8）。文本与脚本步骤支持内嵌编辑。</summary>
public sealed partial class WorkflowStepViewModel : ObservableObject
{
    private readonly MainWindowViewModel _owner;
    private readonly WorkflowViewModel _workflow;
    private readonly int _index;
    private string _editorText = string.Empty;
    private bool _editorLoaded;
    private Encoding? _fileEncoding;
    private bool _fileHasBom;

    public WorkflowStepViewModel(WorkflowStep model, WorkflowViewModel workflow, MainWindowViewModel owner, int index)
    {
        Model = model;
        _workflow = workflow;
        _owner = owner;
        _index = index;
    }

    public WorkflowStep Model { get; }

    public string Id => Model.Id;

    /// <summary>序号只统计非说明步骤；说明块不占序号。</summary>
    public string IndexText => _workflow.Model.Steps
        .Take(_index + 1)
        .Count(step => step.Type != StepType.Note)
        .ToString();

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
        StepType.Item => $"调用条目 · {_owner.GetItemTitle(Model.ItemId)}",
        StepType.Note => "说明",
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

    public bool IsEmbed => IsEditable && !IsNote;

    public string StatusGlyph => IsDone ? "✓" : IsFailed ? "✕" : IndexText;

    public bool IsLast => _index == _workflow.Model.Steps.Count - 1;

    /// <summary>是否可以上移 / 下移（首末项禁用按钮）。</summary>
    public bool CanMoveUp => _index > 0;

    public bool CanMoveDown => _index < _workflow.Model.Steps.Count - 1;

    public bool ShowRail => !IsNote && !IsLast;

    public string RunLabel => IsDone ? "重跑" : "运行";

    public string CompleteLabel => IsDone ? "撤销" : "标记完成";

    public Geometry? StepIcon => BuiltinIcons.Get(Model.Type switch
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

    [ObservableProperty]
    private bool _isExpanded = true;

    [ObservableProperty]
    private bool _isEditorDirty;

    [ObservableProperty]
    private string? _editorHint;

    public string BodyText => Output;

    public bool HasBody => !string.IsNullOrWhiteSpace(Output);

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

    public void RefreshStatus()
    {
        OnPropertyChanged(nameof(IsCompleted));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(CanRun));
        OnPropertyChanged(nameof(Subtitle));
        OnPropertyChanged(nameof(IsEditable));
        OnPropertyChanged(nameof(IsFileBacked));
        OnPropertyChanged(nameof(BodyText));
        OnPropertyChanged(nameof(HasBody));
        OnPropertyChanged(nameof(IsDone));
        OnPropertyChanged(nameof(IsFailed));
        OnPropertyChanged(nameof(IsNote));
        OnPropertyChanged(nameof(IsEmbed));
        OnPropertyChanged(nameof(StatusGlyph));
        OnPropertyChanged(nameof(RunLabel));
        OnPropertyChanged(nameof(CompleteLabel));
        OnPropertyChanged(nameof(StepIcon));
        OnPropertyChanged(nameof(IsLast));
        OnPropertyChanged(nameof(ShowRail));
        OnPropertyChanged(nameof(IndexText));
    }

    partial void OnOutputChanged(string value)
    {
        OnPropertyChanged(nameof(BodyText));
        OnPropertyChanged(nameof(HasBody));
    }

    [RelayCommand]
    private Task RunAsync() => _owner.RunStepAsync(this);

    [RelayCommand]
    private void ToggleComplete() => SetStatus(IsDone ? StepStatus.Pending : StepStatus.Done);

    [RelayCommand]
    private void ReloadEditor() => LoadEditor();

    [RelayCommand]
    private void ToggleExpand() => IsExpanded = !IsExpanded;

    [RelayCommand]
    private void Edit() => _owner.EditStep(this);

    [RelayCommand]
    private void Delete() => _owner.DeleteStep(this);

    [RelayCommand]
    private void MoveUp() => _owner.MoveStep(this, -1);

    [RelayCommand]
    private void MoveDown() => _owner.MoveStep(this, 1);
}
