using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using MyOne.Core;
using MyOne.Core.Models;
using MyOne.Desktop.Services;
using MyOne.Desktop.ViewModels;

namespace MyOne.Desktop.Views;

public partial class ItemEditorWindow : Window
{
    private readonly ItemEditorViewModel _viewModel;

    public ItemEditorWindow(Item item, bool isNew)
    {
        InitializeComponent();
        _viewModel = new ItemEditorViewModel(item, isNew);
        DataContext = _viewModel;
        Title = isNew ? "新建条目" : "编辑条目";
        InputFocus.Attach(this, FocusSink);
    }

    private async void OnBrowseTarget(object? sender, RoutedEventArgs e)
    {
        var type = _viewModel.SelectedType?.Value ?? ActionType.Executable;

        var path = type switch
        {
            ActionType.Script => await PickFileAsync("选择脚本", ["*.bat", "*.cmd", "*.ps1", "*.py"]),
            ActionType.File => await PickFileAsync("选择文件", ["*.*"]),
            ActionType.Folder => await PickFolderAsync("选择文件夹"),
            ActionType.Executable or ActionType.Command => await PickFileAsync("选择程序", ["*.exe", "*.bat", "*.cmd", "*.com"]),
            _ => null
        };

        if (!string.IsNullOrWhiteSpace(path))
        {
            _viewModel.Target = path;
        }
    }

    private async void OnBrowseWorkingDirectory(object? sender, RoutedEventArgs e)
    {
        var path = await PickFolderAsync("选择工作目录");

        if (!string.IsNullOrWhiteSpace(path))
        {
            _viewModel.WorkingDirectory = path;
        }
    }

    private async void OnBrowsePathEntry(object? sender, RoutedEventArgs e)
    {
        if (sender is not Control { DataContext: PathEntryViewModel entry })
        {
            return;
        }

        var path = await PickFolderAsync("选择文件夹");

        if (!string.IsNullOrWhiteSpace(path))
        {
            entry.Value = path;
        }
    }

    private void OnRemovePathEntry(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: PathEntryViewModel entry })
        {
            _viewModel.RemovePathEntry(entry);
        }
    }

    private async void OnBrowseCommandEntry(object? sender, RoutedEventArgs e)
    {
        if (sender is not Control { DataContext: CommandEntryViewModel entry })
        {
            return;
        }

        var path = await PickFileAsync(
            "选择程序",
            ["*.exe", "*.bat", "*.cmd", "*.com"]);

        if (!string.IsNullOrWhiteSpace(path))
        {
            entry.Executable = path;
        }
    }

    private void OnRemoveCommandEntry(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: CommandEntryViewModel entry })
        {
            _viewModel.RemoveCommandEntry(entry);
        }
    }

    private async void OnAppendArgumentFiles(object? sender, RoutedEventArgs e)
    {
        var paths = await PickFilesAsync("选择文件（可多选）", ["*.*"]);

        if (paths.Count > 0)
        {
            _viewModel.Arguments = ItemEditorViewModel.AppendPathArguments(_viewModel.Arguments, paths);
        }
    }

    private async void OnAppendArgumentFolders(object? sender, RoutedEventArgs e)
    {
        var paths = await PickFoldersAsync("选择文件夹（可多选）");

        if (paths.Count > 0)
        {
            _viewModel.Arguments = ItemEditorViewModel.AppendPathArguments(_viewModel.Arguments, paths);
        }
    }

    private async void OnAppendCommandFiles(object? sender, RoutedEventArgs e)
    {
        if (sender is not Control { DataContext: CommandEntryViewModel entry })
        {
            return;
        }

        var paths = await PickFilesAsync("选择文件（可多选）", ["*.*"]);

        if (paths.Count > 0)
        {
            entry.Arguments = ItemEditorViewModel.AppendPathArguments(entry.Arguments, paths);
        }
    }

    private async void OnAppendCommandFolders(object? sender, RoutedEventArgs e)
    {
        if (sender is not Control { DataContext: CommandEntryViewModel entry })
        {
            return;
        }

        var paths = await PickFoldersAsync("选择文件夹（可多选）");

        if (paths.Count > 0)
        {
            entry.Arguments = ItemEditorViewModel.AppendPathArguments(entry.Arguments, paths);
        }
    }

    private async void OnBrowseOpenWith(object? sender, RoutedEventArgs e)
    {
        var path = await PickFileAsync("选择打开程序", ["*.exe"]);

        if (!string.IsNullOrWhiteSpace(path))
        {
            _viewModel.OpenWith = path;
        }
    }

    private async void OnBrowseBrowser(object? sender, RoutedEventArgs e)
    {
        var path = await PickFileAsync("选择浏览器", ["*.exe"]);

        if (!string.IsNullOrWhiteSpace(path))
        {
            _viewModel.Browser = path;
        }
    }

    private async void OnBrowseIcon(object? sender, RoutedEventArgs e)
    {
        var path = await PickFileAsync("选择图标", ["*.png", "*.jpg", "*.jpeg", "*.ico"]);

        if (!string.IsNullOrWhiteSpace(path))
        {
            _viewModel.IconPath = path;
        }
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

    private async Task<string?> PickFileAsync(string title, string[] patterns)
    {
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = title,
                AllowMultiple = false,
                FileTypeFilter = [new FilePickerFileType("文件") { Patterns = patterns }]
            });

            return files.Count > 0 ? files[0].TryGetLocalPath() : null;
        }
        catch (Exception ex)
        {
            Diag.Log($"打开文件选择器失败：{ex.Message}");
            return null;
        }
    }

    private async Task<string?> PickFolderAsync(string title)
    {
        try
        {
            var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = title,
                AllowMultiple = false
            });

            return folders.Count > 0 ? folders[0].TryGetLocalPath() : null;
        }
        catch (Exception ex)
        {
            Diag.Log($"打开文件夹选择器失败：{ex.Message}");
            return null;
        }
    }

    private async Task<IReadOnlyList<string>> PickFilesAsync(string title, string[] patterns)
    {
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = title,
                AllowMultiple = true,
                FileTypeFilter = [new FilePickerFileType("文件") { Patterns = patterns }]
            });

            return files
                .Select(file => file.TryGetLocalPath())
                .Where(path => !string.IsNullOrWhiteSpace(path))
                .Select(path => path!)
                .ToList();
        }
        catch (Exception ex)
        {
            Diag.Log($"打开文件选择器失败：{ex.Message}");
            return [];
        }
    }

    private async Task<IReadOnlyList<string>> PickFoldersAsync(string title)
    {
        try
        {
            var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = title,
                AllowMultiple = true
            });

            return folders
                .Select(folder => folder.TryGetLocalPath())
                .Where(path => !string.IsNullOrWhiteSpace(path))
                .Select(path => path!)
                .ToList();
        }
        catch (Exception ex)
        {
            Diag.Log($"打开文件夹选择器失败：{ex.Message}");
            return [];
        }
    }
}

