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
    }

    public Workflow Model { get; }

    public string Id => Model.Id;

    public string Name => string.IsNullOrWhiteSpace(Model.Name) ? "未命名流程" : Model.Name;

    public string? Description => Model.Description;

    public ObservableCollection<WorkflowStepViewModel> Steps { get; } = [];

    public int TotalCount => Model.Steps.Count(step => step.Type != StepType.Note);

    public int DoneCount => Model.Steps.Count(step => step.Type != StepType.Note && step.Status == StepStatus.Done);

    public string ProgressText => $"{DoneCount} / {TotalCount}";

    public bool HasSteps => Model.Steps.Count > 0;

    public void LoadSteps()
    {
        Steps.Clear();

        for (var index = 0; index < Model.Steps.Count; index++)
        {
            var viewModel = new WorkflowStepViewModel(Model.Steps[index], this, _owner, index);
            viewModel.RefreshStatus();
            viewModel.LoadEditor();
            Steps.Add(viewModel);
        }

        RefreshCurrent();
        RaiseProgressChanged();
    }

    public void NotifyProgress()
    {
        RefreshCurrent();
        RaiseProgressChanged();
    }

    /// <summary>当前步骤 = 第一个待执行的步骤；全部完成时没有当前步骤。</summary>
    private void RefreshCurrent()
    {
        var found = false;

        foreach (var step in Steps)
        {
            var current = !found && !step.IsNote && step.Model.Status == StepStatus.Pending;
            step.IsCurrent = current;

            if (current)
            {
                found = true;
            }
        }
    }

    private void RaiseProgressChanged()
    {
        OnPropertyChanged(nameof(ProgressText));
        OnPropertyChanged(nameof(DoneCount));
        OnPropertyChanged(nameof(TotalCount));
        OnPropertyChanged(nameof(HasSteps));
    }
}
