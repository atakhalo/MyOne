using System.Collections.ObjectModel;
using System.Diagnostics;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MyOne.Core;
using MyOne.Core.Actions;
using MyOne.Core.Models;
using MyOne.Core.Storage;
using MyOne.Desktop.Services;

namespace MyOne.Desktop.ViewModels;

/// <summary>主窗口 ViewModel：组导航、条目卡片、执行与输出。</summary>
public sealed partial class MainWindowViewModel : ObservableObject, IDisposable
{
    private readonly DataStore _store;
    private readonly ActionExecutor _executor;
    private readonly IDialogService _dialogs;
    private readonly List<ItemViewModel> _allItems = [];

    public MainWindowViewModel(DataStore store, ActionExecutor executor, IDialogService dialogs)
    {
        _store = store;
        _executor = executor;
        _dialogs = dialogs;
    }

    public ObservableCollection<GroupViewModel> Groups { get; } = [];

    public ObservableCollection<ItemViewModel> Items { get; } = [];

    public ObservableCollection<TaskViewModel> Tasks { get; } = [];

    public ObservableCollection<WorkflowViewModel> Workflows { get; } = [];

    [ObservableProperty]
    private GroupViewModel? _selectedGroup;

    [ObservableProperty]
    private WorkflowViewModel? _selectedWorkflow;

    [ObservableProperty]
    private TaskViewModel? _activeTask;

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    [ObservableProperty]
    private bool _isStatusError;

    [ObservableProperty]
    private bool _isOutputVisible;

    [ObservableProperty]
    private string _searchText = string.Empty;

    public bool HasGroups => Groups.Count > 0;

    public bool HasWorkflows => Workflows.Count > 0;

    public bool IsWorkflowView => SelectedWorkflow is not null;

    public bool IsGroupView => SelectedWorkflow is null;

    public bool IsEmpty => Items.Count == 0;

    public AppSettings Settings => _store.Settings;

    public string HeaderTitle => SelectedGroup?.Name ?? "MyOne";

    public string HeaderSubtitle
    {
        get
        {
            if (Items.Count == 0)
            {
                return "还没有条目";
            }

            var withChildren = Items.Count(item => item.HasChildren);
            return withChildren > 0
                ? $"{Items.Count} 个条目 · {withChildren} 个带子条目"
                : $"{Items.Count} 个条目";
        }
    }

    public string ItemsSummary => HeaderSubtitle;

    /// <summary>状态栏左侧：优先显示运行反馈，空闲时显示条目统计。</summary>
    public string StatusOrSummary =>
        string.IsNullOrWhiteSpace(StatusMessage) ? ItemsSummary : StatusMessage;

    partial void OnStatusMessageChanged(string value) =>
        OnPropertyChanged(nameof(StatusOrSummary));

    public string HotKeyHint => $"按 {_store.Settings.HotKey} 唤出";

    public event Action? SettingsChanged;

    public void Initialize()
    {
        ReloadGroups();
        ReloadWorkflows();
        SelectedGroup = Groups.FirstOrDefault(g => g.Id == _store.Settings.LastGroupId) ?? Groups.FirstOrDefault();
        LoadItems();
    }

    public ItemViewModel CreateItemViewModel(Item model) => new(model, this);

    public IEnumerable<Item> GetChildItems(string parentId) =>
        _store.Items.Where(item => item.ParentId == parentId).OrderBy(item => item.CreatedAt);

    partial void OnSelectedGroupChanged(GroupViewModel? value)
    {
        if (value is null)
        {
            return;
        }

        if (SelectedWorkflow is not null)
        {
            SelectedWorkflow = null;
        }

        if (_store.Settings.LastGroupId != value.Id)
        {
            _store.Settings.LastGroupId = value.Id;
            _store.SaveSettings();
        }

        LoadItems();
        NotifyViewChanged();
    }

    partial void OnSelectedWorkflowChanged(WorkflowViewModel? value)
    {
        if (value is not null)
        {
            if (SelectedGroup is not null)
            {
                SelectedGroup = null;
            }

            value.LoadSteps();
        }

        NotifyViewChanged();
    }

    private void NotifyViewChanged()
    {
        OnPropertyChanged(nameof(IsWorkflowView));
        OnPropertyChanged(nameof(IsGroupView));
    }

    partial void OnSearchTextChanged(string value) => ApplyFilter();

    private void ReloadGroups()
    {
        Groups.Clear();

        foreach (var group in _store.Groups.OrderBy(g => g.Order).ThenBy(g => g.Name, StringComparer.CurrentCulture))
        {
            Groups.Add(new GroupViewModel(group));
        }

        OnPropertyChanged(nameof(HasGroups));
    }

    private void ReloadWorkflows()
    {
        Workflows.Clear();

        foreach (var workflow in _store.Workflows.OrderBy(w => w.Name, StringComparer.CurrentCulture))
        {
            Workflows.Add(new WorkflowViewModel(workflow, this));
        }

        OnPropertyChanged(nameof(HasWorkflows));
    }

    private void LoadItems()
    {
        _allItems.Clear();
        Items.Clear();

        if (SelectedGroup is not null)
        {
            foreach (var entry in SelectedGroup.Model.Entries)
            {
                if (entry.IsPlaceholder)
                {
                    continue;
                }

                var model = _store.Items.FirstOrDefault(item => item.Id == entry.ItemId);
                if (model is null)
                {
                    continue;
                }

                var viewModel = CreateItemViewModel(model);
                viewModel.LoadIcon();
                viewModel.LoadChildren();
                Items.Add(viewModel);
                _allItems.Add(viewModel);
            }
        }

        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            ApplyFilter();
            return;
        }

        NotifyItemsChanged();
    }

    private void ApplyFilter()
    {
        var query = SearchText.Trim();
        Items.Clear();

        foreach (var viewModel in _allItems)
        {
            if (query.Length == 0 || Matches(viewModel, query))
            {
                Items.Add(viewModel);
            }
        }

        NotifyItemsChanged();
    }

    private static bool Matches(ItemViewModel viewModel, string query) =>
        viewModel.Title.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
        (viewModel.Note?.Contains(query, StringComparison.CurrentCultureIgnoreCase) ?? false) ||
        viewModel.Model.Tags.Any(tag => tag.Contains(query, StringComparison.CurrentCultureIgnoreCase)) ||
        (viewModel.Model.Action.Target?.Contains(query, StringComparison.CurrentCultureIgnoreCase) ?? false);

    private void NotifyItemsChanged()
    {
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(HeaderTitle));
        OnPropertyChanged(nameof(HeaderSubtitle));
        OnPropertyChanged(nameof(ItemsSummary));
        OnPropertyChanged(nameof(StatusOrSummary));
        SelectedGroup?.RefreshCount();
    }

    public async Task RunItemAsync(ItemViewModel item)
    {
        if (item.IsRunning)
        {
            return;
        }

        var task = new TaskViewModel(item.Title);
        Tasks.Insert(0, task);

        while (Tasks.Count > 20)
        {
            Tasks.RemoveAt(Tasks.Count - 1);
        }

        ActiveTask = task;

        // 只有会产生输出的动作才展开输出面板，其余动作不打断当前视图。
        var producesOutput = item.Model.Action.Type
            is ActionType.Script or ActionType.Command or ActionType.CommandSet;

        if (producesOutput)
        {
            IsOutputVisible = true;
        }

        item.IsRunning = true;
        item.IsFailed = false;
        item.StatusText = "运行中…";
        SetStatus($"正在执行：{item.Title}", false);

        try
        {
            var token = task.Cancellation.Token;
            var result = await Task.Run(
                () => _executor.ExecuteAsync(
                    item.Model,
                    line => Dispatcher.UIThread.Post(() => task.Append(line)),
                    token),
                token);

            task.IsRunning = false;
            task.Status = result.Message ?? (result.Success ? "完成" : "失败");
            task.IsFailed = !result.Success;

            item.IsFailed = !result.Success;
            item.StatusText = result.Success ? "已完成" : result.Message ?? "失败";

            SetStatus($"{item.Title}：{task.Status}", !result.Success);

            if (!result.Success && !string.IsNullOrWhiteSpace(result.Error))
            {
                task.Append(result.Error);
            }

            if (result.Success)
            {
                _ = ClearStatusLater(item, "已完成");
            }
        }
        catch (OperationCanceledException)
        {
            task.IsRunning = false;
            task.Status = "已取消";
            task.IsFailed = true;
            item.StatusText = "已取消";
            SetStatus($"{item.Title}：已取消", true);
        }
        catch (Exception ex)
        {
            Diag.Log($"执行任务异常：{ex}");
            task.IsRunning = false;
            task.Status = "执行出错";
            task.IsFailed = true;
            task.Append(ex.Message);
            item.IsFailed = true;
            item.StatusText = "出错";
            SetStatus($"{item.Title}：{ex.Message}", true);
        }
        finally
        {
            item.IsRunning = false;
            task.Complete();
        }
    }

    private void SetStatus(string message, bool isError)
    {
        StatusMessage = message;
        IsStatusError = isError;
    }

    public void SetStatusMessage(string message, bool isError = false) => SetStatus(message, isError);

    private async Task ClearStatusLater(ItemViewModel item, string expected)
    {
        await Task.Delay(2500);

        if (item.StatusText == expected)
        {
            item.StatusText = null;
        }
    }

    public void MoveItem(ItemViewModel item, int offset)
    {        if (SelectedGroup is null)
        {
            return;
        }

        var entries = SelectedGroup.Model.Entries;
        var index = entries.FindIndex(entry => !entry.IsPlaceholder && entry.ItemId == item.Id);

        if (index < 0)
        {
            return;
        }

        var target = index + offset;

        // 跳过占位槽位
        while (target >= 0 && target < entries.Count && entries[target].IsPlaceholder)
        {
            target += offset;
        }

        if (target < 0 || target >= entries.Count)
        {
            return;
        }

        (entries[index], entries[target]) = (entries[target], entries[index]);
        _store.SaveGroups();
        LoadItems();
    }

    /// <summary>拖拽排序：把 source 移到 target 之前。</summary>
    public void MoveItemBefore(ItemViewModel source, ItemViewModel target)
    {
        if (SelectedGroup is null)
        {
            return;
        }

        var entries = SelectedGroup.Model.Entries;
        var sourceIndex = entries.FindIndex(entry => !entry.IsPlaceholder && entry.ItemId == source.Id);

        if (sourceIndex < 0)
        {
            return;
        }

        var moving = entries[sourceIndex];
        entries.RemoveAt(sourceIndex);

        var targetIndex = entries.FindIndex(entry => !entry.IsPlaceholder && entry.ItemId == target.Id);

        if (targetIndex < 0)
        {
            targetIndex = entries.Count;
        }

        entries.Insert(targetIndex, moving);
        _store.SaveGroups();
        LoadItems();
    }

    public ItemViewModel? FindItem(string id) =>
        _allItems.FirstOrDefault(item => item.Id == id);

    /// <summary>只刷新某个条目的子条目面板，避免编辑 / 删除子条目后整页重建、面板收起。</summary>
    private void RefreshChildrenOf(string parentId)
    {
        var parent = _allItems.FirstOrDefault(item => item.Id == parentId);

        if (parent is null)
        {
            LoadItems();
            return;
        }

        parent.LoadChildren();
        NotifyItemsChanged();
    }

    /// <summary>在资源管理器中定位条目目标（文件选中、文件夹打开）。</summary>
    public void OpenContainingFolder(ItemViewModel item)
    {
        var target = item.Model.Action.Target?.Trim().Trim('"');

        if (string.IsNullOrWhiteSpace(target))
        {
            SetStatus($"{item.Title}：没有可定位的路径", true);
            return;
        }

        try
        {
            string arguments;

            if (File.Exists(target))
            {
                arguments = $"/select,\"{target}\"";
            }
            else if (Directory.Exists(target))
            {
                arguments = $"\"{target}\"";
            }
            else
            {
                var directory = Path.GetDirectoryName(target);

                if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
                {
                    SetStatus($"找不到「{target}」所在目录", true);
                    return;
                }

                arguments = $"\"{directory}\"";
            }

            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = arguments,
                UseShellExecute = true
            });

            SetStatusMessage($"已打开：{Path.GetFileName(target)} 所在目录");
        }
        catch (Exception ex)
        {
            Diag.Log($"打开所在目录失败：{ex.Message}");
            SetStatus($"打开所在目录失败：{ex.Message}", true);
        }
    }

    [RelayCommand]
    private async Task NewGroupAsync()
    {
        var name = await _dialogs.PromptTextAsync("新建条目组", "组名称", "新组");

        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        var group = new ItemGroup { Name = name.Trim(), Order = _store.Groups.Count };
        _store.Groups.Add(group);
        _store.SaveGroups();

        ReloadGroups();
        SelectedGroup = Groups.FirstOrDefault(g => g.Id == group.Id);
    }

    [RelayCommand]
    private async Task RenameGroupAsync()
    {
        if (SelectedGroup is null)
        {
            return;
        }

        var name = await _dialogs.PromptTextAsync("重命名条目组", "组名称", SelectedGroup.Name);

        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        SelectedGroup.Model.Name = name.Trim();
        _store.SaveGroups();
        ReloadGroups();
        SelectedGroup = Groups.FirstOrDefault(g => g.Id == SelectedGroup?.Id) ?? Groups.FirstOrDefault();
    }

    [RelayCommand]
    private async Task DeleteGroupAsync()
    {
        if (SelectedGroup is null)
        {
            return;
        }

        var group = SelectedGroup;

        if (!await _dialogs.ConfirmAsync("删除条目组", $"将删除条目组「{group.Name}」。组内条目不会被删除。"))
        {
            return;
        }

        _store.Groups.RemoveAll(g => g.Id == group.Model.Id);
        _store.SaveGroups();

        ReloadGroups();
        SelectedGroup = Groups.FirstOrDefault();
    }

    [RelayCommand]
    private async Task NewItemAsync()
    {
        if (SelectedGroup is null)
        {
            await _dialogs.ShowMessageAsync("提示", "请先创建一个条目组。");
            return;
        }

        var draft = new Item
        {
            Title = "新条目",
            Action = new ActionDefinition { Type = ActionType.Executable }
        };

        var edited = await _dialogs.EditItemAsync(draft, isNew: true);

        if (edited is null)
        {
            return;
        }

        edited.Title = string.IsNullOrWhiteSpace(edited.Title) ? "未命名" : edited.Title.Trim();
        edited.CreatedAt = DateTimeOffset.Now;
        edited.UpdatedAt = DateTimeOffset.Now;

        _store.Items.Add(edited);
        SelectedGroup.Model.Entries.Add(new GroupEntry { ItemId = edited.Id });
        _store.SaveItems();
        _store.SaveGroups();

        LoadItems();
    }

    public async void EditItem(ItemViewModel item)
    {
        try
        {
            var edited = await _dialogs.EditItemAsync(item.Model.Clone(), isNew: false);

            if (edited is null)
            {
                return;
            }

            edited.UpdatedAt = DateTimeOffset.Now;
            var index = _store.Items.FindIndex(existing => existing.Id == edited.Id);

            if (index >= 0)
            {
                _store.Items[index] = edited;
            }

            _store.SaveItems();

            if (!string.IsNullOrWhiteSpace(edited.ParentId))
            {
                RefreshChildrenOf(edited.ParentId);
            }
            else
            {
                LoadItems();
            }
        }
        catch (Exception ex)
        {
            Diag.Log($"编辑条目失败：{ex}");
        }
    }

    public async void DeleteItem(ItemViewModel item)
    {
        try
        {
            var childCount = _store.Items.Count(existing => existing.ParentId == item.Id);
            var message = childCount > 0
                ? $"将删除「{item.Title}」及其 {childCount} 个子条目，并从所有条目组中移除。此操作不可撤销。"
                : $"将删除「{item.Title}」，并从所有条目组中移除。此操作不可撤销。";

            if (!await _dialogs.ConfirmAsync("删除条目", message))
            {
                return;
            }

            _store.Items.RemoveAll(existing => existing.Id == item.Id || existing.ParentId == item.Id);

            foreach (var group in _store.Groups)
            {
                group.Entries.RemoveAll(entry => entry.ItemId == item.Id);
            }

            _store.SaveItems();
            _store.SaveGroups();

            if (!string.IsNullOrWhiteSpace(item.Model.ParentId))
            {
                RefreshChildrenOf(item.Model.ParentId);
                return;
            }

            ReloadGroups();
            SelectedGroup = Groups.FirstOrDefault(g => g.Id == SelectedGroup?.Id) ?? Groups.FirstOrDefault();
        }
        catch (Exception ex)
        {
            Diag.Log($"删除条目失败：{ex}");
        }
    }

    public async void AddChildItem(ItemViewModel parent)
    {
        try
        {
            var draft = new Item
            {
                Title = "子条目",
                ParentId = parent.Id,
                Action = new ActionDefinition { Type = ActionType.Executable }
            };

            var edited = await _dialogs.EditItemAsync(draft, isNew: true);

            if (edited is null)
            {
                return;
            }

            edited.Title = string.IsNullOrWhiteSpace(edited.Title) ? "子条目" : edited.Title.Trim();
            edited.ParentId = parent.Id;
            edited.CreatedAt = DateTimeOffset.Now;
            edited.UpdatedAt = DateTimeOffset.Now;

            _store.Items.Add(edited);
            _store.SaveItems();
            RefreshChildrenOf(parent.Id);
        }
        catch (Exception ex)
        {
            Diag.Log($"添加子条目失败：{ex}");
        }
    }

    [RelayCommand]
    private async Task OpenSettingsAsync()
    {
        var updated = await _dialogs.EditSettingsAsync(_store.Settings, _store.Paths.Root);

        if (updated is null)
        {
            return;
        }

        _store.ApplySettings(updated);
        SettingsChanged?.Invoke();
    }

    [RelayCommand]
    private void ToggleOutput() => IsOutputVisible = !IsOutputVisible;

    [RelayCommand]
    private void OpenDataFolder()
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"\"{_store.Paths.Root}\"",
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            Diag.Log($"打开数据目录失败：{ex.Message}");
        }
    }

    // ===== 流程编排（需求 5.8） =====

    public void SaveWorkflows() => _store.SaveWorkflows();

    public string GetItemTitle(string? itemId)
    {
        if (string.IsNullOrWhiteSpace(itemId))
        {
            return "（未设置条目）";
        }

        return _store.Items.FirstOrDefault(item => item.Id == itemId)?.Title ?? "（条目已删除）";
    }

    public async Task RunStepAsync(WorkflowStepViewModel step)
    {
        if (step.IsRunning || !step.CanRun)
        {
            return;
        }

        step.IsRunning = true;
        step.ClearOutput();
        step.SetStatus(StepStatus.Running);

        var task = new TaskViewModel(step.Title);
        Tasks.Insert(0, task);

        while (Tasks.Count > 20)
        {
            Tasks.RemoveAt(Tasks.Count - 1);
        }

        ActiveTask = task;
        IsOutputVisible = true;

        try
        {
            var token = task.Cancellation.Token;
            ExecutionResult result;

            if (step.Model.Type == StepType.Item)
            {
                var item = _store.Items.FirstOrDefault(candidate => candidate.Id == step.Model.ItemId);

                if (item is null)
                {
                    step.SetStatus(StepStatus.Failed);
                    SetStatus($"{step.Title}：关联条目不存在", true);
                    return;
                }

                result = await Task.Run(
                    () => _executor.ExecuteAsync(
                        item,
                        line => Dispatcher.UIThread.Post(() =>
                        {
                            task.Append(line);
                            step.AppendOutput(line);
                        }),
                        token),
                    token);
            }
            else
            {
                var scriptPath = step.Model.Type == StepType.ScriptFile
                    ? step.Model.FilePath
                    : WriteStepScript(step.Model);

                if (string.IsNullOrWhiteSpace(scriptPath) || !File.Exists(scriptPath))
                {
                    step.SetStatus(StepStatus.Failed);
                    SetStatus($"{step.Title}：脚本文件不存在", true);
                    return;
                }

                var tempItem = new Item
                {
                    Title = step.Title,
                    Action = new ActionDefinition { Type = ActionType.Script, Target = scriptPath }
                };

                result = await Task.Run(
                    () => _executor.ExecuteAsync(
                        tempItem,
                        line => Dispatcher.UIThread.Post(() =>
                        {
                            task.Append(line);
                            step.AppendOutput(line);
                        }),
                        token),
                    token);
            }

            task.IsRunning = false;
            task.Status = result.Message ?? (result.Success ? "完成" : "失败");
            task.IsFailed = !result.Success;

            step.SetStatus(result.Success ? StepStatus.Done : StepStatus.Failed);
            step.IsExpanded = true;
            SetStatus($"{step.Title}：{task.Status}", !result.Success);

            if (!string.IsNullOrWhiteSpace(result.Error))
            {
                task.Append(result.Error);
                step.AppendOutput(result.Error);
            }
        }
        catch (OperationCanceledException)
        {
            step.SetStatus(StepStatus.Pending);
            SetStatus($"{step.Title}：已取消", true);
        }
        catch (Exception ex)
        {
            Diag.Log($"流程步骤执行失败：{ex}");
            step.SetStatus(StepStatus.Failed);
            step.AppendOutput(ex.Message);
            SetStatus($"{step.Title}：{ex.Message}", true);
        }
        finally
        {
            step.IsRunning = false;
            task.Complete();
        }
    }

    private static string WriteStepScript(WorkflowStep step)
    {
        var directory = Path.Combine(Path.GetTempPath(), "MyOne", "workflow");
        Directory.CreateDirectory(directory);

        var isCmd = string.Equals(step.Interpreter, "cmd", StringComparison.OrdinalIgnoreCase);
        var path = Path.Combine(directory, step.Id + (isCmd ? ".cmd" : ".ps1"));
        var content = step.Content ?? string.Empty;

        if (isCmd)
        {
            File.WriteAllText(path, "@echo off\r\nchcp 65001 >nul\r\n" + content, new System.Text.UTF8Encoding(false));
        }
        else
        {
            File.WriteAllText(path, content, new System.Text.UTF8Encoding(true));
        }

        return path;
    }

    public async void EditStep(WorkflowStepViewModel step)
    {
        try
        {
            var edited = await _dialogs.EditWorkflowStepAsync(step.Model.Clone(), _store.Items);

            if (edited is null || SelectedWorkflow is null)
            {
                return;
            }

            var steps = SelectedWorkflow.Model.Steps;
            var index = steps.FindIndex(candidate => candidate.Id == edited.Id);

            if (index < 0)
            {
                return;
            }

            steps[index] = edited;
            SaveWorkflows();
            SelectedWorkflow.LoadSteps();
        }
        catch (Exception ex)
        {
            Diag.Log($"编辑步骤失败：{ex}");
        }
    }

    public async void DeleteStep(WorkflowStepViewModel step)
    {
        try
        {
            if (SelectedWorkflow is null)
            {
                return;
            }

            if (!await _dialogs.ConfirmAsync("删除步骤", $"确定要删除「{step.Title}」这一步吗？"))
            {
                return;
            }

            SelectedWorkflow.Model.Steps.RemoveAll(candidate => candidate.Id == step.Id);
            SaveWorkflows();
            SelectedWorkflow.LoadSteps();
        }
        catch (Exception ex)
        {
            Diag.Log($"删除步骤失败：{ex}");
        }
    }

    public void MoveStep(WorkflowStepViewModel step, int offset)
    {
        if (SelectedWorkflow is null)
        {
            return;
        }

        var steps = SelectedWorkflow.Model.Steps;
        var index = steps.FindIndex(candidate => candidate.Id == step.Id);
        var target = index + offset;

        if (index < 0 || target < 0 || target >= steps.Count)
        {
            return;
        }

        (steps[index], steps[target]) = (steps[target], steps[index]);
        SaveWorkflows();
        SelectedWorkflow.LoadSteps();
    }

    [RelayCommand]
    private async Task AddStepAsync()
    {
        if (SelectedWorkflow is null)
        {
            return;
        }

        var draft = new WorkflowStep { Type = StepType.Item };
        var edited = await _dialogs.EditWorkflowStepAsync(draft, _store.Items);

        if (edited is null)
        {
            return;
        }

        SelectedWorkflow.Model.Steps.Add(edited);
        SaveWorkflows();
        SelectedWorkflow.LoadSteps();
    }

    [RelayCommand]
    private void ResetWorkflow()
    {
        if (SelectedWorkflow is null)
        {
            return;
        }

        foreach (var step in SelectedWorkflow.Model.Steps)
        {
            step.Status = StepStatus.Pending;
            step.CompletedAt = null;
        }

        SaveWorkflows();
        SelectedWorkflow.LoadSteps();
        SetStatusMessage("流程已重置");
    }

    [RelayCommand]
    private async Task NewWorkflowAsync()
    {
        var name = await _dialogs.PromptTextAsync("新建流程", "流程名称", "新流程");

        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        var workflow = new Workflow { Name = name.Trim() };
        _store.Workflows.Add(workflow);
        SaveWorkflows();
        ReloadWorkflows();
        SelectedWorkflow = Workflows.FirstOrDefault(candidate => candidate.Id == workflow.Id);
    }

    [RelayCommand]
    private async Task EditWorkflowAsync()
    {
        if (SelectedWorkflow is null)
        {
            return;
        }

        var edited = await _dialogs.EditWorkflowAsync(SelectedWorkflow.Model);

        if (edited is null)
        {
            return;
        }

        var index = _store.Workflows.FindIndex(candidate => candidate.Id == edited.Id);

        if (index >= 0)
        {
            _store.Workflows[index] = edited;
        }

        SaveWorkflows();
        ReloadWorkflows();
        SelectedWorkflow = Workflows.FirstOrDefault(candidate => candidate.Id == edited.Id);
        SetStatusMessage("流程已更新");
    }

    [RelayCommand]
    private async Task DeleteWorkflowAsync()
    {
        if (SelectedWorkflow is null)
        {
            return;
        }

        var workflow = SelectedWorkflow;

        if (!await _dialogs.ConfirmAsync("删除流程", $"确定要删除流程「{workflow.Name}」吗？"))
        {
            return;
        }

        _store.Workflows.RemoveAll(candidate => candidate.Id == workflow.Model.Id);
        SaveWorkflows();
        ReloadWorkflows();
        SelectedWorkflow = null;
        SelectedGroup = Groups.FirstOrDefault();
    }

    public void Dispose()
    {
        foreach (var task in Tasks)
        {
            task.Cancellation.Cancel();
        }
    }
}
