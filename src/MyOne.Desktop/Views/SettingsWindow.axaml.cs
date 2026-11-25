using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using MyOne.Core;
using MyOne.Core.Models;
using MyOne.Desktop.ViewModels;

namespace MyOne.Desktop.Views;

public partial class SettingsWindow : Window
{
    private readonly SettingsViewModel _viewModel;

    public SettingsWindow(AppSettings settings, string dataDirectory)
    {
        InitializeComponent();
        _viewModel = new SettingsViewModel(settings, dataDirectory);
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

    private void OnOpenDataFolder(object? sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"\"{_viewModel.DataDirectory}\"",
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            Diag.Log($"打开数据目录失败：{ex.Message}");
        }
    }
}
