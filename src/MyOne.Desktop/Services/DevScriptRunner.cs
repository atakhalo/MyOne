using System.Reflection;
using System.Text.Json;
using System.Windows.Input;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using MyOne.Core;

namespace MyOne.Desktop.Services;

/// <summary>
/// 开发者模式脚本：按顺序执行 click / invoke / wait / screenshot 步骤。
/// 截图直接渲染可视树，因此不需要窗口在前台，也能截到 Flyout 的 Popup。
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

        /// <summary>window（默认）或 popup。</summary>
        public string? Target { get; set; }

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
                    Click(control);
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

    private static Control? Find(Window window, string? automationId)
    {
        if (string.IsNullOrWhiteSpace(automationId))
        {
            return null;
        }

        return window
            .GetVisualDescendants()
            .OfType<Control>()
            .FirstOrDefault(control =>
            {
                var id = AutomationProperties.GetAutomationId(control);
                return !string.IsNullOrEmpty(id) &&
                       id.StartsWith(automationId, StringComparison.OrdinalIgnoreCase);
            });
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

    private static void Click(Control control)
    {
        if (control is ListBox listBox)
        {
            listBox.SelectedIndex = 0;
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
            return;
        }

        if (button.Command?.CanExecute(button.CommandParameter) == true)
        {
            button.Command.Execute(button.CommandParameter);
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

    private static Visual? GetPopupVisual(Control? control)    {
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
}
