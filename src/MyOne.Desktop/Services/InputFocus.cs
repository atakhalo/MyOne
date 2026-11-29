using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace MyOne.Desktop.Services;

/// <summary>
/// Avalonia 点击非可聚焦区域不会让文本框失焦，光标与焦点会一直留在输入框里。
/// 这里挂 Tunnel 阶段的 PointerPressed：点击源不在 TextBox 内、且当前焦点是 TextBox 时，
/// 把焦点交给一个 0×0 的失焦锚点，从而触发 LostFocus（步骤编辑区靠它保存）。
/// </summary>
internal static class InputFocus
{
    public static void Attach(Window window, Control sink)
    {
        window.AddHandler(
            InputElement.PointerPressedEvent,
            (_, e) => Clear(window, sink, e.Source),
            RoutingStrategies.Tunnel);
    }

    private static void Clear(Window window, Control sink, object? source)
    {
        if (source is Visual visual && visual.FindAncestorOfType<TextBox>(includeSelf: true) is not null)
        {
            return;
        }

        if (window.FocusManager?.GetFocusedElement() is TextBox)
        {
            sink.Focus();
        }
    }
}
