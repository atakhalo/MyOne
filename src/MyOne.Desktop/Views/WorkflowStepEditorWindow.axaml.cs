using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using MyOne.Core;
using MyOne.Core.Models;
using MyOne.Desktop.Services;
using MyOne.Desktop.ViewModels;

namespace MyOne.Desktop.Views;

public partial class WorkflowStepEditorWindow : Window
{
    private readonly WorkflowStepEditorViewModel _viewModel;

    public WorkflowStepEditorWindow(
        WorkflowStep step,
        IReadOnlyList<Item> items,
        IReadOnlyList<WorkflowStep> steps)
    {
        InitializeComponent();
        _viewModel = new WorkflowStepEditorViewModel(step, items, steps);
        DataContext = _viewModel;

        InputFocus.Attach(this, FocusSink);
    }

    private void OnSave(object? sender, RoutedEventArgs e)
    {
        var result = _viewModel.BuildResult();

        if (result is null)
        {
            return;
        }

        Close(result);
    }

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(null);

    private void OnTitleBarPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            BeginMoveDrag(e);
        }
    }

    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Close(null);
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            OnSave(sender, e);
            e.Handled = true;
        }
    }

    /// <summary>创建或编辑流程内嵌条目：内嵌条目只属于这一步，不写入条目列表。</summary>
    private async void OnEditEmbeddedItem(object? sender, RoutedEventArgs e)
    {
        try
        {
            var existing = _viewModel.EmbeddedItem;
            var draft = existing?.Clone() ?? new Item
            {
                Title = string.IsNullOrWhiteSpace(_viewModel.Title) ? "内嵌条目" : _viewModel.Title,
                Action = new ActionDefinition { Type = ActionType.Executable }
            };

            var editor = new ItemEditorWindow(draft, isNew: existing is null);
            var edited = await editor.ShowDialog<Item?>(this);

            if (edited is not null)
            {
                _viewModel.SetEmbeddedItem(edited);
            }
        }
        catch (Exception ex)
        {
            Diag.Log($"编辑内嵌条目失败：{ex}");
        }
    }

    private void OnClearEmbeddedItem(object? sender, RoutedEventArgs e) => _viewModel.SetEmbeddedItem(null);

    private async void OnBrowseFile(object? sender, RoutedEventArgs e)
    {
        try
        {
            var isScript = _viewModel.IsScriptFile;
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = isScript ? "选择脚本文件" : "选择文本文件",
                AllowMultiple = false,
                FileTypeFilter =
                [
                    new FilePickerFileType(isScript ? "脚本" : "文本")
                    {
                        Patterns = isScript
                            ? ["*.ps1", "*.bat", "*.cmd"]
                            : ["*.txt", "*.md", "*.json", "*.log", "*.ps1", "*.bat", "*.cmd", "*.*"]
                    }
                ]
            });

            if (files.Count > 0 && files[0].TryGetLocalPath() is { } path)
            {
                _viewModel.FilePath = path;
            }
        }
        catch (Exception ex)
        {
            Diag.Log($"选择文件失败：{ex.Message}");
        }
    }
}


