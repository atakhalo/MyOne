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

    public string ProgressText =>
        $"{Model.Steps.Count(step => step.Status == StepStatus.Done)} / {Model.Steps.Count}";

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

        OnPropertyChanged(nameof(ProgressText));
        OnPropertyChanged(nameof(HasSteps));
    }

    public void NotifyProgress()
    {
        OnPropertyChanged(nameof(ProgressText));
        OnPropertyChanged(nameof(HasSteps));
    }
}
