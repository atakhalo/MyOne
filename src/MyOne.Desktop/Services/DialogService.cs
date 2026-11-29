using Avalonia.Controls;
using MyOne.Core.Models;
using MyOne.Desktop.Views;

namespace MyOne.Desktop.Services;

/// <summary>对话框实现：把窗口交互收敛到一处，保持 ViewModel 可测。</summary>
public sealed class DialogService : IDialogService
{
    private Window? _owner;

    public void Attach(Window owner) => _owner = owner;

    private Window Owner => _owner ?? throw new InvalidOperationException("对话框所有者尚未设置。");

    public async Task<Item?> EditItemAsync(Item item, bool isNew)
    {
        var window = new ItemEditorWindow(item, isNew);
        return await window.ShowDialog<Item?>(Owner);
    }

    public async Task<WorkflowStep?> EditWorkflowStepAsync(
        WorkflowStep step,
        IReadOnlyList<Item> items,
        IReadOnlyList<WorkflowStep> steps)
    {
        var window = new WorkflowStepEditorWindow(step, items, steps);
        return await window.ShowDialog<WorkflowStep?>(Owner);
    }

    public async Task<Workflow?> EditWorkflowAsync(Workflow workflow)
    {
        var window = new WorkflowEditorWindow(workflow);
        return await window.ShowDialog<Workflow?>(Owner);
    }

    public async Task<AppSettings?> EditSettingsAsync(AppSettings current, string dataDirectory)
    {
        var window = new SettingsWindow(current, dataDirectory);
        return await window.ShowDialog<AppSettings?>(Owner);
    }

    public Task<string?> PromptTextAsync(string title, string label, string? initialValue) =>
        DialogWindow.PromptAsync(Owner, title, label, initialValue);

    public Task<bool> ConfirmAsync(string title, string message) =>
        DialogWindow.ConfirmAsync(Owner, title, message);

    public Task ShowMessageAsync(string title, string message) =>
        DialogWindow.ShowMessageAsync(Owner, title, message);
}
