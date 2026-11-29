using System.Reflection;
using System.Text.Json;
using System.Windows.Input;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using MyOne.Core;

namespace MyOne.Desktop.Services;

/// <summary>
/// 开发者模式脚本：按顺序执行 wait / click / invoke / screenshot / focus / type / pointer / log / exit。
/// 截图直接渲染可视树，因此不需要窗口在前台，也能截到 Flyout 的 Popup。
/// 控件查找范围包含主窗口与当前打开的对话框，只命中可见控件。
/// </summary>
public static class DevScriptRunner
{
    private sealed class Step
    {
        public string Action { get; set; } = string.Empty;

        /// <summary>AutomationId，按前缀匹配（如 children.）。</summary>
        public string? AutomationId { get; set; }

        /// <summary>invoke 用：在控件 DataContext 上调用的无参公共方法。</summary>
        public string? Method { get; set; }

        public string? Path { get; set; }

        /// <summary>window（默认）/ dialog / popup。</summary>
        public string? Target { get; set; }

        /// <summary>点击 ListBox / ComboBox 时选中的下标，默认 0。</summary>
        public int? Index { get; set; }

        /// <summary>type 用：写入文本框的文本。</summary>
        public string? Text { get; set; }

        public int Ms { get; set; }
    }

    public static async Task RunAsync(Window window, string scriptPath)
    {
        var json = await File.ReadAllTextAsync(scriptPath);
        var steps = JsonSerializer.Deserialize<List<Step>>(
            json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? [];

        Control? lastClicked = null;
        Diag.Log($"开发脚本开始：{scriptPath}（{steps.Count} 步）");

        foreach (var step in steps)
        {
            Diag.Log($"脚本步骤：{step.Action} {step.AutomationId ?? step.Path}");

            switch (step.Action)
            {
                case "wait":
                    await Task.Delay(Math.Max(0, step.Ms));
                    break;

                case "click":
                    var control = Find(window, step.AutomationId);
                    if (control is null)
                    {
                        Diag.Log($"未找到控件：{step.AutomationId}");
                        break;
                    }

                    lastClicked = control;
                    Click(control, step.Index);
                    break;

                case "invoke":
                    var target = Find(window, step.AutomationId);
                    if (target is null)
                    {
                        Diag.Log($"未找到控件：{step.AutomationId}");
                        break;
                    }

                    lastClicked = target;
                    Invoke(target, step.Method);
                    break;

                case "focus":
                    var focusTarget = Find(window, step.AutomationId);
                    if (focusTarget is InputElement input)
                    {
                        input.Focus();
                        Diag.Log($"已聚焦：{Describe(focusTarget)}");
                    }
                    else
                    {
                        Diag.Log($"无法聚焦：{step.AutomationId}");
                    }

                    break;

                case "type":
                    var textBox = Find(window, step.AutomationId) as TextBox;
                    if (textBox is null)
                    {
                        Diag.Log($"未找到文本框：{step.AutomationId}");
                        break;
                    }

                    textBox.Text = step.Text ?? string.Empty;
                    break;

                case "log":
                    LogState(window, step);
                    break;

                case "pointer":
                    // 合成一次真实的 PointerPressed 路由，用来验证「点击空白处让文本框失焦」这类交互。
                    RaisePointerPressed(window, Find(window, step.AutomationId) as Visual);
                    break;

                case "screenshot":
                    await Task.Delay(200);
                    Capture(window, step, lastClicked);
                    break;

                case "exit":
                    Diag.Log("脚本请求退出");
                    return;
            }
        }

        Diag.Log("开发脚本执行完成");
    }

    /// <summary>合成 PointerPressed：source 为空时目标是窗口本身。</summary>
    private static void RaisePointerPressed(Window window, Visual? source)
    {
        try
        {
            var target = source ?? window;
            var pointer = new Avalonia.Input.Pointer(Avalonia.Input.Pointer.GetNextFreeId(), PointerType.Mouse, true);
            var properties = new PointerPointProperties(
                RawInputModifiers.LeftMouseButton,
                PointerUpdateKind.LeftButtonPressed);
            var args = new PointerPressedEventArgs(
                target,
                pointer,
                window,
                new Point(20, 20),
                (ulong)Environment.TickCount64,
                properties,
                KeyModifiers.None,
                1);

            if (target is InputElement input)
            {
                input.RaiseEvent(args);
            }
            else
            {
                window.RaiseEvent(args);
            }
            var described = target as Control is { } control ? Describe(control) : target.GetType().Name;
            Diag.Log($"已派发 PointerPressed：{described}");
        }
        catch (Exception ex)
        {
            Diag.Log($"派发 PointerPressed 失败：{ex.GetType().Name} {ex.Message}");
        }
    }

    /// <summary>输出脚本可观察的状态：焦点控件、文本框内容、DataContext 属性。</summary>
    private static void LogState(Window window, Step step)
    {
        if (string.Equals(step.Method, "text", StringComparison.OrdinalIgnoreCase))
        {
            var textBox = Find(window, step.AutomationId) as TextBox;
            var value = textBox?.Text is { } text ? Escape(text) : "（未找到）";
            Diag.Log($"状态：text[{step.AutomationId}] = {value}");
            return;
        }

        if (string.Equals(step.Method, "size", StringComparison.OrdinalIgnoreCase))
        {
            var sized = Find(window, step.AutomationId);
            Diag.Log(sized is null
                ? $"状态：size[{step.AutomationId}] = （未找到）"
                : $"状态：size[{step.AutomationId}] bounds={sized.Bounds.Width:F1} desired={sized.DesiredSize.Width:F1}");
            return;
        }

        if (string.Equals(step.Method, "prop", StringComparison.OrdinalIgnoreCase))
        {
            var dataContext = Find(window, step.AutomationId)?.DataContext;
            var property = dataContext?.GetType().GetProperty(step.Text ?? string.Empty);
            Diag.Log($"状态：{step.Text} = {property?.GetValue(dataContext)?.ToString() ?? "（无）"}");
            return;
        }

        var focused = TopLevel.GetTopLevel(window)?.FocusManager?.GetFocusedElement();
        var described = focused is Control control
            ? Describe(control)
            : focused?.GetType().Name ?? "（无）";

        Diag.Log($"状态：focused = {described}");
    }

    private static string Describe(Control control)
    {
        var id = AutomationProperties.GetAutomationId(control);
        return string.IsNullOrEmpty(id)
            ? control.GetType().Name
            : $"{control.GetType().Name}#{id}";
    }

    private static Control? Find(Window window, string? automationId)
    {
        if (string.IsNullOrWhiteSpace(automationId))
        {
            return null;
        }

        foreach (var candidate in EnumerateWindows(window))
        {
            var found = candidate
                .GetVisualDescendants()
                .OfType<Control>()
                .FirstOrDefault(control =>
                {
                    // 只命中可见控件：模板里的隐藏副本（如被折叠的步骤按钮）会先出现在可视树里。
                    if (!control.IsEffectivelyVisible)
                    {
                        return false;
                    }

                    var id = AutomationProperties.GetAutomationId(control);
                    return !string.IsNullOrEmpty(id) &&
                           id.StartsWith(automationId, StringComparison.OrdinalIgnoreCase);
                });

            if (found is not null)
            {
                return found;
            }
        }

        return null;
    }

    private static IEnumerable<Window> EnumerateWindows(Window window)
    {
        yield return window;

        if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop)
        {
            yield break;
        }

        foreach (var candidate in desktop.Windows)
        {
            if (!ReferenceEquals(candidate, window) && candidate.IsVisible)
            {
                yield return candidate;
            }
        }
    }

    /// <summary>
    /// 在控件 DataContext 上调用无参公共方法：用于双击底栏、切换标签等无法用鼠标合成的交互，
    /// 仍走 ViewModel 的同一段逻辑，不依赖窗口在前台。
    /// </summary>
    private static void Invoke(Control control, string? methodName)
    {
        if (string.IsNullOrWhiteSpace(methodName))
        {
            Diag.Log("invoke 未指定 method");
            return;
        }

        var dataContext = control.DataContext;

        if (dataContext is null)
        {
            Diag.Log($"invoke 目标没有 DataContext：{methodName}");
            return;
        }

        var method = dataContext.GetType()
            .GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .FirstOrDefault(candidate =>
                candidate.Name == methodName && candidate.GetParameters().Length == 0);

        if (method is null)
        {
            // 没有同名方法时退化为执行 {method}Command 命令（如 OpenFolder → OpenFolderCommand）。
            var commandProperty = dataContext.GetType().GetProperty(methodName + "Command");

            if (commandProperty?.GetValue(dataContext) is ICommand command && command.CanExecute(null))
            {
                command.Execute(null);
                Diag.Log($"已执行命令属性：{dataContext.GetType().Name}.{methodName}Command");
                return;
            }

            Diag.Log($"未找到方法：{dataContext.GetType().Name}.{methodName}");
            return;
        }

        try
        {
            method.Invoke(dataContext, null);
            Diag.Log($"已调用：{dataContext.GetType().Name}.{methodName}");
        }
        catch (Exception ex)
        {
            Diag.Log($"调用 {methodName} 失败：{ex}");
        }
    }

    private static void Click(Control control, int? index)
    {
        if (control is SelectingItemsControl selecting)
        {
            selecting.SelectedIndex = index ?? 0;
            return;
        }

        if (control is not Button button)
        {
            // 非按钮控件（磁贴等）：执行 DataContext 上的 RunCommand。
            if (control.DataContext is { } dataContext &&
                dataContext.GetType().GetProperty("RunCommand")?.GetValue(dataContext) is ICommand run &&
                run.CanExecute(null))
            {
                run.Execute(null);
            }

            return;
        }

        if (button.Flyout is { } flyout)
        {
            flyout.ShowAt(button);
            Diag.Log($"已打开浮层：{Describe(button)}");
            return;
        }

        if (button.Command is null)
        {
            Diag.Log($"按钮没有 Command：{Describe(button)}");
        }
        else if (button.Command.CanExecute(button.CommandParameter))
        {
            button.Command.Execute(button.CommandParameter);
            Diag.Log($"已执行命令：{Describe(button)}");
            return;
        }
        else
        {
            Diag.Log($"命令不可执行：{Describe(button)}");
            return;
        }

        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }

    private static void Capture(Window window, Step step, Control? lastClicked)
    {
        var path = step.Path ?? "screenshot.png";
        var fullPath = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

        var visual = (step.Target ?? "window") switch
        {
            "popup" => GetPopupVisual(lastClicked),
            "dialog" => GetDialog(window),
            _ => window
        };

        if (visual is null)
        {
            Diag.Log("没有可渲染的目标窗口");
            return;
        }

        var scaling = (visual as TopLevel ?? TopLevel.GetTopLevel(visual))?.RenderScaling ?? 1;
        var width = (int)Math.Round(visual.Bounds.Width * scaling);
        var height = (int)Math.Round(visual.Bounds.Height * scaling);

        if (width <= 0 || height <= 0)
        {
            Diag.Log($"截图尺寸无效：{width}×{height}");
            return;
        }

        using var bitmap = new RenderTargetBitmap(
            new PixelSize(width, height),
            new Vector(96 * scaling, 96 * scaling));
        bitmap.Render(visual);
        bitmap.Save(fullPath);
        Diag.Log($"截图已保存：{fullPath}（{width}×{height}）");
    }

    private static Window? GetDialog(Window owner)
    {
        if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop)
        {
            return null;
        }

        return desktop.Windows.LastOrDefault(window => window.IsVisible && !ReferenceEquals(window, owner));
    }

    private static Visual? GetPopupVisual(Control? control)
    {
        if (control is not Button { Flyout: { } flyout })
        {
            return null;
        }

        var popupProperty = typeof(PopupFlyoutBase).GetProperty(
            "Popup",
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        var popup = popupProperty?.GetValue(flyout);

        if (popup is null)
        {
            return null;
        }

        var hostProperty = popup.GetType().GetProperty(
            "Host",
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        var host = hostProperty?.GetValue(popup);

        return host as Visual;
    }

    private static string Escape(string value) =>
        value.Replace("\r", "\\r").Replace("\n", "\\n");
}
