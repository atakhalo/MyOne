using System.Collections.ObjectModel;
using MyOne.Core.Models;
using CommunityToolkit.Mvvm.ComponentModel;

namespace MyOne.Desktop.ViewModels;

/// <summary>左侧导航中的工作流（需求 5.8）。</summary>
public sealed partial class WorkflowViewModel : ObservableObject
{
    private readonly MainWindowViewModel _owner;

    public WorkflowViewModel(Workflow model, MainWindowViewModel owner)
    {
        Model = model;
        _owner = owner;
        RecalculateCounts();
    }

    public Workflow Model { get; }

    public string Id => Model.Id;

    public string Name => string.IsNullOrWhiteSpace(Model.Name) ? "未命名流程" : Model.Name;

    public string? Description => Model.Description;

    /// <summary>顶层显示项：所有步骤，但关联到某个步骤的说明会挂到宿主卡片的 AttachedNotes 里。</summary>
    public ObservableCollection<WorkflowStepViewModel> Steps { get; } = [];

    private int _totalCount;

    private int _doneCount;

    /// <summary>统计进度的步骤数：独立说明也是步骤，只有关联说明不单独计数。</summary>
    public int TotalCount => _totalCount;

    public int DoneCount => _doneCount;

    public string ProgressText => $"{DoneCount} / {TotalCount}";

    public bool HasSteps => Model.Steps.Count > 0;

    public void LoadSteps()
    {
        Steps.Clear();

        // 关联说明：NoteStepId 指向一个存在的非说明步骤时，跟随宿主渲染。
        var hostIds = BuildHostIds();
        var attached = new Dictionary<string, List<WorkflowStep>>(StringComparer.Ordinal);

        foreach (var step in Model.Steps)
        {
            if (!IsAttachedNote(step, hostIds))
            {
                continue;
            }

            if (!attached.TryGetValue(step.NoteStepId!, out var notes))
            {
                notes = [];
                attached[step.NoteStepId!] = notes;
            }

            notes.Add(step);
        }

        var ordinal = 0;

        for (var index = 0; index < Model.Steps.Count; index++)
        {
            var step = Model.Steps[index];

            if (IsAttachedNote(step, hostIds))
            {
                continue;
            }

            ordinal++;
            var viewModel = CreateStep(step, ordinal);

            // 说明指向的步骤已被删除：退化为独立说明。
            if (step.Type == StepType.Note &&
                !string.IsNullOrWhiteSpace(step.NoteStepId) &&
                !hostIds.Contains(step.NoteStepId))
            {
                viewModel.MarkHostMissing();
            }

            Steps.Add(viewModel);

            if (attached.TryGetValue(step.Id, out var notes))
            {
                foreach (var note in notes)
                {
                    viewModel.AttachedNotes.Add(CreateStep(note, 0));
                }

                viewModel.RefreshAttachment();
            }
        }

        // 尾部步骤不画连通线（关联说明不占列表位置）。
        for (var index = 0; index < Steps.Count; index++)
        {
            Steps[index].IsLast = index == Steps.Count - 1;
        }

        RefreshCurrent();
        RaiseProgressChanged();
    }

    public void NotifyProgress()
    {
        RefreshCurrent();
        RaiseProgressChanged();
    }

    /// <summary>是否可以上移 / 下移：跳过关联说明（它们跟随宿主渲染，不占列表位置）。</summary>
    public bool CanMove(string stepId, int offset) => FindMoveTarget(stepId, offset) >= 0;

    /// <summary>交换步骤位置；返回是否真的移动了。</summary>
    public bool MoveStep(string stepId, int offset)
    {
        var target = FindMoveTarget(stepId, offset);
        var steps = Model.Steps;
        var index = target < 0 ? -1 : steps.FindIndex(candidate => candidate.Id == stepId);

        if (index < 0)
        {
            return false;
        }

        (steps[index], steps[target]) = (steps[target], steps[index]);
        return true;
    }

    private int FindMoveTarget(string stepId, int offset)
    {
        var steps = Model.Steps;
        var hostIds = BuildHostIds();
        var index = steps.FindIndex(candidate => candidate.Id == stepId);

        if (index < 0)
        {
            return -1;
        }

        var target = index + offset;

        while (target >= 0 && target < steps.Count && IsAttachedNote(steps[target], hostIds))
        {
            target += offset;
        }

        return target >= 0 && target < steps.Count ? target : -1;
    }

    private HashSet<string> BuildHostIds() => new(
        Model.Steps.Where(step => step.Type != StepType.Note).Select(step => step.Id),
        StringComparer.Ordinal);

    private WorkflowStepViewModel CreateStep(WorkflowStep step, int ordinal)
    {
        var viewModel = new WorkflowStepViewModel(step, this, _owner, ordinal);
        viewModel.RefreshStatus();
        viewModel.LoadEditor();
        return viewModel;
    }

    private static bool IsAttachedNote(WorkflowStep step, HashSet<string> hostIds) =>
        step.Type == StepType.Note &&
        !string.IsNullOrWhiteSpace(step.NoteStepId) &&
        hostIds.Contains(step.NoteStepId);

    /// <summary>当前步骤 = 第一个待执行的步骤（独立说明也算一步）；全部完成时没有当前步骤。</summary>
    private void RefreshCurrent()
    {
        var found = false;

        foreach (var step in Steps)
        {
            var current = !found && step.Model.Status == StepStatus.Pending;
            step.IsCurrent = current;

            if (current)
            {
                found = true;
            }
        }
    }

    private void RaiseProgressChanged()
    {
        RecalculateCounts();

        OnPropertyChanged(nameof(ProgressText));
        OnPropertyChanged(nameof(DoneCount));
        OnPropertyChanged(nameof(TotalCount));
        OnPropertyChanged(nameof(HasSteps));
    }

    /// <summary>统计口径：关联说明不单独计数，其余步骤（含独立说明）都算一步。</summary>
    private void RecalculateCounts()
    {
        var hostIds = BuildHostIds();
        _totalCount = Model.Steps.Count(step => !IsAttachedNote(step, hostIds));
        _doneCount = Model.Steps.Count(step =>
            !IsAttachedNote(step, hostIds) && step.Status == StepStatus.Done);
    }
}
