using System.ComponentModel;
using System.Reflection;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MyOne.Core;
using MyOne.Desktop.Services;
using MyOne.Desktop.ViewModels;

namespace MyOne.Desktop.Views;

public partial class MainWindow : Window
{
    private readonly MainWindowViewModel _viewModel;
    private TaskViewModel? _watchedTask;

    public MainWindow(MainWindowViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;

        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        _viewModel.SettingsChanged += OnSettingsChanged;
        PropertyChanged += OnWindowPropertyChanged;

        AddHandler(PointerPressedEvent, OnWindowPointerPressed, RoutingStrategies.Tunnel);
        InputFocus.Attach(this, FocusSink);

        WatchTask(viewModel.ActiveTask);
    }

    /// <summary>托盘是否可用；不可用时关闭按钮改为真正退出。</summary>
    public bool TrayAvailable { get; set; } = true;

    public void ShowAndActivate()
    {
        Show();

        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Activate();
    }

    public static void ApplyTheme(string theme)
    {
        if (Application.Current is null)
        {
            return;
        }

        // 界面固定深色单主题（设计稿第 14 节），不再跟随系统或设置切换。
        Application.Current.RequestedThemeVariant = ThemeVariant.Dark;
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        UpdateWindowStateVisuals();
        RegisterWndProcHook();
    }

    private void OnWindowPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == WindowStateProperty)
        {
            UpdateWindowStateVisuals();
        }
    }

    private void UpdateWindowStateVisuals()
    {
        var maximized = WindowState == WindowState.Maximized;
        MaximizeGlyph.IsVisible = !maximized;
        RestoreGlyph.IsVisible = maximized;
    }

    private const uint WmNcCalcSize = 0x0083;

    private bool _wndProcHookRegistered;

    /// <summary>
    /// 扩展客户区让窗口最大化时客户区覆盖到屏幕外（含屏幕底部的任务栏隐藏触发条），任务栏就唤不出来。
    /// 这里挂 Win32 消息钩子，在 WM_NCCALCSIZE 中把最大化客户区改为显示器工作区（任务栏自动隐藏时
    /// 再让开底部 2px 触发条），客户区与浏览器最大化一致；圆角和边框仍在窗口外扩部分（屏幕外）。
    /// </summary>
    private void RegisterWndProcHook()
    {
        if (_wndProcHookRegistered)
        {
            return;
        }

        var add = typeof(Win32Properties).GetMethod(
            nameof(Win32Properties.AddWndProcHookCallback),
            BindingFlags.Public | BindingFlags.Static);

        var target = typeof(MainWindow).GetMethod(
            nameof(OnWndProcHook),
            BindingFlags.NonPublic | BindingFlags.Instance);

        if (add is null || target is null)
        {
            Diag.Log("主窗口消息钩子注册失败：Avalonia Win32 API 不可用。");
            return;
        }

        var hookType = add.GetParameters()[1].ParameterType;
        var hook = Delegate.CreateDelegate(hookType, this, target, throwOnBindFailure: false);

        if (hook is null)
        {
            Diag.Log("主窗口消息钩子注册失败：回调签名不匹配。");
            return;
        }

        add.Invoke(null, [this, hook]);
        _wndProcHookRegistered = true;

        // 钩子注册晚于窗口首次 WM_NCCALCSIZE，主动让系统重算一次客户区。
        var handle = TryGetPlatformHandle()?.Handle;

        if (handle is not null && handle.Value != IntPtr.Zero)
        {
            NativeMethods.SetWindowPos(
                handle.Value,
                IntPtr.Zero,
                0,
                0,
                0,
                0,
                NativeMethods.SwpNoMove | NativeMethods.SwpNoSize | NativeMethods.SwpNoZOrder |
                NativeMethods.SwpNoActivate | NativeMethods.SwpFrameChanged);
        }
    }

    private IntPtr OnWndProcHook(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg != WmNcCalcSize || wParam == IntPtr.Zero || !NativeMethods.IsZoomed(hwnd))
        {
            return IntPtr.Zero;
        }

        var monitor = NativeMethods.MonitorFromWindow(hwnd, NativeMethods.MonitorDefaultToNearest);
        var info = new NativeMethods.MonitorInfo { Size = Marshal.SizeOf<NativeMethods.MonitorInfo>() };

        if (!NativeMethods.GetMonitorInfo(monitor, ref info))
        {
            return IntPtr.Zero;
        }

        var work = info.Work;

        // 任务栏自动隐藏时工作区等于整屏，底部露出的 2px 触发条若被客户区盖住，任务栏就唤不出来。
        if (work.Bottom - work.Top >= info.Monitor.Bottom - info.Monitor.Top)
        {
            work.Bottom -= 2;
        }

        Marshal.WriteInt32(lParam, 0, work.Left);
        Marshal.WriteInt32(lParam, 4, work.Top);
        Marshal.WriteInt32(lParam, 8, work.Right);
        Marshal.WriteInt32(lParam, 12, work.Bottom);

        handled = true;
        return IntPtr.Zero;
    }

    private void OnTitleBarDoubleTapped(object? sender, TappedEventArgs e) => ToggleMaximize();

    private void OnToggleMaximize(object? sender, RoutedEventArgs e) => ToggleMaximize();

    private void ToggleMaximize()
    {
        WindowState = WindowState == WindowState.Maximized
            ? WindowState.Normal
            : WindowState.Maximized;
        UpdateWindowStateVisuals();
    }

    private static class NativeMethods
    {
        public const int MonitorDefaultToNearest = 2;

        public const uint SwpNoSize = 0x0001;
        public const uint SwpNoMove = 0x0002;
        public const uint SwpNoZOrder = 0x0004;
        public const uint SwpNoActivate = 0x0010;
        public const uint SwpFrameChanged = 0x0020;

        [StructLayout(LayoutKind.Sequential)]
        public struct Rect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct MonitorInfo
        {
            public int Size;
            public Rect Monitor;
            public Rect Work;
            public uint Flags;
        }

        [DllImport("user32.dll")]
        public static extern bool GetWindowRect(IntPtr hWnd, out Rect rect);

        [DllImport("user32.dll")]
        public static extern IntPtr MonitorFromWindow(IntPtr hwnd, int flags);

        [DllImport("user32.dll")]
        public static extern bool GetMonitorInfo(IntPtr hMonitor, ref MonitorInfo info);

        [DllImport("user32.dll")]
        public static extern bool IsZoomed(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool SetWindowPos(
            IntPtr hWnd,
            IntPtr hWndInsertAfter,
            int x,
            int y,
            int cx,
            int cy,
            uint flags);
    }

    private void WatchTask(TaskViewModel? task)
    {
        if (_watchedTask is not null)
        {
            _watchedTask.PropertyChanged -= OnTaskPropertyChanged;
        }

        _watchedTask = task;

        if (_watchedTask is not null)
        {
            _watchedTask.PropertyChanged += OnTaskPropertyChanged;
        }
    }

    private void OnTaskPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(TaskViewModel.OutputText))
        {
            OutputScroll.ScrollToEnd();
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainWindowViewModel.ActiveTask))
        {
            WatchTask(_viewModel.ActiveTask);
            ScrollOutputToEnd();
        }
        else if (e.PropertyName == nameof(MainWindowViewModel.IsOutputVisible) &&
                 _viewModel.IsOutputVisible)
        {
            ScrollOutputToEnd();
        }
    }

    /// <summary>切换标签或重新展开面板后，日志滚动到最新一行。</summary>
    private void ScrollOutputToEnd() =>
        Dispatcher.UIThread.Post(OutputScroll.ScrollToEnd, DispatcherPriority.Background);

    /// <summary>切换任务标签；标签内的关闭按钮自行处理点击。</summary>
    private void OnTaskChipTapped(object? sender, TappedEventArgs e)
    {
        if (e.Source is Control source && source.FindAncestorOfType<Button>(includeSelf: true) is not null)
        {
            return;
        }

        if (sender is Control { DataContext: TaskViewModel task })
        {
            _viewModel.SelectTask(task);
            e.Handled = true;
        }
    }

    private void OnCloseTaskClicked(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: TaskViewModel task })
        {
            _viewModel.CloseTask(task);
            e.Handled = true;
        }
    }

    /// <summary>任务标签过多时，滚轮横向滚动标签条。</summary>
    private void OnTaskTabsPointerWheel(object? sender, PointerWheelEventArgs e)
    {
        if (sender is not ScrollViewer scroll || e.Delta.Y == 0)
        {
            return;
        }

        var maxOffset = Math.Max(0, scroll.Extent.Width - scroll.Viewport.Width);

        if (maxOffset <= 0)
        {
            return;
        }

        scroll.Offset = new Vector(
            Math.Clamp(scroll.Offset.X - e.Delta.Y * 48, 0, maxOffset),
            0);

        e.Handled = true;
    }

    /// <summary>底栏双击：唤出输出面板（有任务时），运行中优先切到运行中的任务。</summary>
    private void OnStatusBarDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (!_viewModel.HasTasks)
        {
            return;
        }

        _viewModel.ShowOutput();
        e.Handled = true;
    }

    private void OnSettingsChanged() => ApplyTheme(_viewModel.Settings.Theme);

    private void OnTitleBarPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            BeginMoveDrag(e);
        }
    }

    private void OnMinimize(object? sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void OnClose(object? sender, RoutedEventArgs e) => Hide();

    /// <summary>无边框窗口需要自行处理边缘拖拽改变大小。</summary>
    private void OnWindowPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (WindowState == WindowState.Maximized ||
            !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }

        var position = e.GetPosition(this);
        const double edge = 6;
        var left = position.X <= edge;
        var right = position.X >= Bounds.Width - edge;
        var top = position.Y <= edge;
        var bottom = position.Y >= Bounds.Height - edge;

        WindowEdge? target = (left, right, top, bottom) switch
        {
            (true, _, true, _) => WindowEdge.NorthWest,
            (_, true, true, _) => WindowEdge.NorthEast,
            (true, _, _, true) => WindowEdge.SouthWest,
            (_, true, _, true) => WindowEdge.SouthEast,
            (true, _, _, _) => WindowEdge.West,
            (_, true, _, _) => WindowEdge.East,
            (_, _, true, _) => WindowEdge.North,
            (_, _, _, true) => WindowEdge.South,
            _ => null
        };

        if (target is null)
        {
            return;
        }

        BeginResizeDrag(target.Value, e);
        e.Handled = true;
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape)
        {
            return;
        }

        if (_viewModel.IsOutputVisible)
        {
            _viewModel.IsOutputVisible = false;
            e.Handled = true;
            return;
        }

        Hide();
        e.Handled = true;
    }

    private void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (!TrayAvailable)
        {
            return;
        }

        e.Cancel = true;
        Hide();
    }

    private async void OnCopyOutput(object? sender, RoutedEventArgs e)
    {
        var text = _viewModel.ActiveTask?.OutputText;

        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;

        if (clipboard is not null)
        {
            await clipboard.SetTextAsync(text);
            _viewModel.SetStatusMessage("输出已复制到剪贴板");
        }
    }

    private void OnCardTapped(object? sender, TappedEventArgs e)
    {
        if (sender is not Control { DataContext: ItemViewModel item })
        {
            return;
        }

        // 卡片内的子条目按钮自行处理点击，避免同时执行主功能。
        if (e.Source is Control source && source.FindAncestorOfType<Button>(includeSelf: true) is not null)
        {
            return;
        }

        ((Control)sender).Focus();
        ExecuteItem(item);
        e.Handled = true;
    }

    private void OnCardKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Enter or Key.Space))
        {
            return;
        }

        if (sender is Control { DataContext: ItemViewModel item })
        {
            ExecuteItem(item);
            e.Handled = true;
        }
    }

    private static void ExecuteItem(ItemViewModel item)
    {
        if (item.RunCommand.CanExecute(null))
        {
            item.RunCommand.Execute(null);
        }
    }

    private Point? _cardDragStart;
    private PointerPressedEventArgs? _cardDragArgs;
    private ItemViewModel? _cardDragItem;
    private ItemViewModel? _dropTarget;

    private void OnCardPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is not Control { DataContext: ItemViewModel item } ||
            !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }

        // 子条目按钮等内部控件自行处理，不启动拖动。
        if (e.Source is Control source && source.FindAncestorOfType<Button>(includeSelf: true) is not null)
        {
            return;
        }

        _cardDragStart = e.GetPosition(this);
        _cardDragArgs = e;
        _cardDragItem = item;
    }

    private async void OnCardPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_cardDragStart is not { } start || _cardDragArgs is null || _cardDragItem is null)
        {
            return;
        }

        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            ResetCardDrag();
            return;
        }

        var current = e.GetPosition(this);

        if (Math.Abs(current.X - start.X) < 6 && Math.Abs(current.Y - start.Y) < 6)
        {
            return;
        }

        var item = _cardDragItem;
        var data = new DataObject();
        data.Set("myone/item", item.Id);
        var trigger = _cardDragArgs;
        ResetCardDrag();

        await DragDrop.DoDragDrop(trigger, data, DragDropEffects.Move);
        ClearDropTarget();
    }

    private void OnCardDragOver(object? sender, DragEventArgs e)
    {
        if (!e.Data.Contains("myone/item"))
        {
            e.DragEffects = DragDropEffects.None;
            return;
        }

        e.DragEffects = DragDropEffects.Move;

        if (sender is Control { DataContext: ItemViewModel target } &&
            !ReferenceEquals(_dropTarget, target))
        {
            ClearDropTarget();
            _dropTarget = target;
            target.IsDropTarget = true;
        }
    }

    private void OnCardDrop(object? sender, DragEventArgs e)
    {
        if (sender is not Control { DataContext: ItemViewModel target } ||
            e.Data.Get("myone/item") is not string sourceId)
        {
            return;
        }

        var source = _viewModel.FindItem(sourceId);

        if (source is null || source == target)
        {
            ClearDropTarget();
            return;
        }

        try
        {
            _viewModel.MoveItemBefore(source, target);
            e.Handled = true;
        }
        finally
        {
            ClearDropTarget();
        }
    }

    private void ClearDropTarget()
    {
        if (_dropTarget is not null)
        {
            _dropTarget.IsDropTarget = false;
            _dropTarget = null;
        }
    }

    private void ResetCardDrag()
    {
        _cardDragStart = null;
        _cardDragArgs = null;
        _cardDragItem = null;
    }

    private void OnStepEditorLostFocus(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: WorkflowStepViewModel step })
        {
            step.SaveEditor();
        }
    }

    private void OnSaveStepEditor(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: WorkflowStepViewModel step })
        {
            step.SaveEditor();
            _viewModel.SetStatusMessage("已保存");
        }
    }

    /// <summary>子条目面板按磁贴宽度居中：面板宽度随子条目数量变化，打开前 / 打开时按当前磁贴计算偏移。</summary>
    private void OnChildrenStripPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is Button { DataContext: ItemViewModel item, Flyout: Flyout flyout })
        {
            flyout.HorizontalOffset = item.PanelOffsetX;
        }
    }

    private void OnChildrenFlyoutOpened(object? sender, EventArgs e)
    {
        if (sender is not Flyout flyout)
        {
            return;
        }

        var dataContext = (flyout.Target as Control)?.DataContext
            ?? (flyout.Content as Control)?.DataContext;

        if (dataContext is ItemViewModel item)
        {
            flyout.HorizontalOffset = item.PanelOffsetX;
        }
    }

    private void OnWorkflowContextMenuOpened(object? sender, RoutedEventArgs e)
    {
        if (sender is ContextMenu menu && ResolveWorkflow(menu) is { } workflow)
        {
            _viewModel.SelectedWorkflow = workflow;
        }
    }

    private void OnEditWorkflowClicked(object? sender, RoutedEventArgs e)
    {
        if (sender is MenuItem menuItem && ResolveWorkflow(menuItem) is { } workflow)
        {
            _viewModel.SelectedWorkflow = workflow;
        }

        if (_viewModel.EditWorkflowCommand.CanExecute(null))
        {
            _viewModel.EditWorkflowCommand.Execute(null);
        }
    }

    private void OnDeleteWorkflowClicked(object? sender, RoutedEventArgs e)
    {
        if (sender is MenuItem menuItem && ResolveWorkflow(menuItem) is { } workflow)
        {
            _viewModel.SelectedWorkflow = workflow;
        }

        if (_viewModel.DeleteWorkflowCommand.CanExecute(null))
        {
            _viewModel.DeleteWorkflowCommand.Execute(null);
        }
    }

    private static WorkflowViewModel? ResolveWorkflow(object? sender) => sender switch
    {
        ContextMenu { DataContext: WorkflowViewModel workflow } => workflow,
        ContextMenu { PlacementTarget.DataContext: WorkflowViewModel workflow } => workflow,
        MenuItem { DataContext: WorkflowViewModel workflow } => workflow,
        _ => null
    };
}

