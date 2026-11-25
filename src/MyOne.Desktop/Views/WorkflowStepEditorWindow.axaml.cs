using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using MyOne.Core;
using MyOne.Core.Models;
using MyOne.Desktop.ViewModels;

namespace MyOne.Desktop.Views;

public partial class WorkflowStepEditorWindow : Window
{
    private readonly WorkflowStepEditorViewModel _viewModel;

    public WorkflowStepEditorWindow(WorkflowStep step, IReadOnlyList<Item> items)
    {
        InitializeComponent();
        _viewModel = new WorkflowStepEditorViewModel(step, items);
        DataContext = _viewModel;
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
