using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Styling;
using Avalonia.VisualTree;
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

        WatchTask(viewModel.ActiveTask);

        // 首次显示前尽量先摆成铺满；Screens 尚不可用时由 OnOpened 兜底。
        ApplyFullscreenBounds();
    }

    /// <summary>托盘是否可用；不可用时关闭按钮改为真正退出。</summary>
    public bool TrayAvailable { get; set; } = true;

    /// <summary>是否处于铺满模式：占满工作区，替代无边框窗口的系统最大化。</summary>
    private bool _isFullscreen = true;

    /// <summary>任务栏自动隐藏时露出的显示触发条高度（物理像素），窗口需要让出它。</summary>
    private const int TaskbarTriggerPixels = 2;

    /// <summary>
    /// 无边框窗口使用系统最大化会盖住任务栏及其自动隐藏触发条，导致鼠标移到底部也唤不出任务栏。
    /// 这里改为铺满工作区；任务栏自动隐藏时（工作区=整屏）再让出底部触发条。
    /// </summary>
    private void ApplyFullscreenBounds()
    {
        var screen = Screens?.ScreenFromWindow(this) ?? Screens?.Primary;
        if (screen is null)
        {
            return;
        }

        var area = screen.WorkingArea;
        var scaling = screen.Scaling <= 0 ? 1 : screen.Scaling;
        var reserve = area.Height >= screen.Bounds.Height ? TaskbarTriggerPixels : 0;

        Position = new PixelPoint(area.X, area.Y);
        Width = area.Width / scaling;
        Height = Math.Max(MinHeight, (area.Height - reserve) / scaling);
    }

    public void ShowAndActivate()
    {
        Show();

        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        if (_isFullscreen)
        {
            ApplyFullscreenBounds();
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
        ApplyFullscreenBounds();
        UpdateWindowStateVisuals();
    }

    private void OnWindowPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property != WindowStateProperty)
        {
            return;
        }

        if (WindowState == WindowState.Maximized)
        {
            // 系统快捷键（Win+Up 等）会产生系统最大化，无边框窗口这时会覆盖任务栏；统一退回铺满模式。
            WindowState = WindowState.Normal;
            _isFullscreen = true;
            ApplyFullscreenBounds();
        }

        UpdateWindowStateVisuals();
    }

    private void UpdateWindowStateVisuals()
    {
        MaximizeGlyph.IsVisible = !_isFullscreen;
        RestoreGlyph.IsVisible = _isFullscreen;
    }

    private void OnTitleBarDoubleTapped(object? sender, TappedEventArgs e) => ToggleMaximize();

    private void OnToggleMaximize(object? sender, RoutedEventArgs e) => ToggleMaximize();

    private void ToggleMaximize()
    {
        if (_isFullscreen)
        {
            EnterWindowed();
        }
        else
        {
            _isFullscreen = true;
            ApplyFullscreenBounds();
        }

        UpdateWindowStateVisuals();
    }

    private void EnterWindowed()
    {
        _isFullscreen = false;

        const double width = 1200;
        const double height = 900;
        var screen = Screens?.ScreenFromWindow(this) ?? Screens?.Primary;
        var scaling = screen is null || screen.Scaling <= 0 ? 1 : screen.Scaling;

        Width = width;
        Height = height;

        if (screen is not null)
        {
            var area = screen.WorkingArea;
            Position = new PixelPoint(
                area.X + Math.Max(0, (area.Width - (int)Math.Round(width * scaling)) / 2),
                area.Y + Math.Max(0, (area.Height - (int)Math.Round(height * scaling)) / 2));
        }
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
        }
    }

    private void OnSettingsChanged() => ApplyTheme(_viewModel.Settings.Theme);

    private void OnTitleBarPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        // 铺满时不拖动窗口，避免把窗口拖离铺满位置；双击标题栏仍走 ToggleMaximize。
        if (_isFullscreen)
        {
            return;
        }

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
        if (_isFullscreen ||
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
