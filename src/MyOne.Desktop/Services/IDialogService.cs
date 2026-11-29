using MyOne.Core.Models;

namespace MyOne.Desktop.Services;

/// <summary>对话框抽象，使 ViewModel 不直接依赖窗口。</summary>
public interface IDialogService
{
    Task<Item?> EditItemAsync(Item item, bool isNew);

    Task<WorkflowStep?> EditWorkflowStepAsync(
        WorkflowStep step,
        IReadOnlyList<Item> items,
        IReadOnlyList<WorkflowStep> steps);

    Task<Workflow?> EditWorkflowAsync(Workflow workflow);

    Task<AppSettings?> EditSettingsAsync(AppSettings current, string dataDirectory);

    Task<string?> PromptTextAsync(string title, string label, string? initialValue);

    Task<bool> ConfirmAsync(string title, string message);

    Task ShowMessageAsync(string title, string message);
}
