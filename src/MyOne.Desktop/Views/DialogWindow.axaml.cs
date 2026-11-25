using Avalonia.Controls;
using Avalonia.Interactivity;

namespace MyOne.Desktop.Views;

/// <summary>通用对话框：提示、确认、文本输入。</summary>
public partial class DialogWindow : Window
{
    private bool _confirmMode;
    private bool _inputMode;

    public DialogWindow()
    {
        InitializeComponent();
    }

    public static Task ShowMessageAsync(Window owner, string title, string message)
    {
        var dialog = new DialogWindow { Title = title };
        dialog.MessageText.Text = message;
        return dialog.ShowDialog(owner);
    }

    public static async Task<bool> ConfirmAsync(Window owner, string title, string message)
    {
        var dialog = new DialogWindow { Title = title, _confirmMode = true };
        dialog.MessageText.Text = message;
        return await dialog.ShowDialog<bool>(owner);
    }

    public static async Task<string?> PromptAsync(Window owner, string title, string label, string? initialValue)
    {
        var dialog = new DialogWindow { Title = title, _inputMode = true };
        dialog.MessageText.Text = label;
        dialog.InputBox.Text = initialValue ?? string.Empty;
        var accepted = await dialog.ShowDialog<bool>(owner);
        return accepted ? dialog.InputBox.Text : null;
    }

    private void OnAccept(object? sender, RoutedEventArgs e)
    {
        if (_confirmMode || _inputMode)
        {
            Close(true);
            return;
        }

        Close();
    }

    private void OnCancel(object? sender, RoutedEventArgs e)
    {
        if (_confirmMode || _inputMode)
        {
            Close(false);
            return;
        }

        Close();
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);

        InputBox.IsVisible = _inputMode;
        AcceptButton.IsVisible = _confirmMode || _inputMode;
        CancelButton.Content = _confirmMode ? "取消" : "关闭";

        if (_inputMode)
        {
            InputBox.Focus();
            InputBox.SelectAll();
        }
        else
        {
            AcceptButton.Focus();
        }
    }
}
