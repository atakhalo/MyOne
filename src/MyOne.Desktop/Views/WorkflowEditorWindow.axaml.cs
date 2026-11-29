using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using MyOne.Core.Models;
using MyOne.Desktop.Services;

namespace MyOne.Desktop.Views;

/// <summary>流程名称与说明的编辑对话框。</summary>
public partial class WorkflowEditorWindow : Window
{
    private readonly Workflow _workflow;

    public WorkflowEditorWindow(Workflow workflow)
    {
        InitializeComponent();
        _workflow = workflow;
        NameBox.Text = workflow.Name;
        DescriptionBox.Text = workflow.Description ?? string.Empty;
        Opened += (_, _) => NameBox.Focus();
        InputFocus.Attach(this, FocusSink);
    }

    private void OnSave(object? sender, RoutedEventArgs e)
    {
        var name = NameBox.Text?.Trim();

        if (string.IsNullOrWhiteSpace(name))
        {
            ErrorText.Text = "请填写流程名称。";
            return;
        }

        var description = DescriptionBox.Text?.Trim();

        Close(new Workflow
        {
            Id = _workflow.Id,
            Name = name,
            Description = string.IsNullOrWhiteSpace(description) ? null : description,
            Steps = _workflow.Steps,
            LastRunAt = _workflow.LastRunAt
        });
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
}
