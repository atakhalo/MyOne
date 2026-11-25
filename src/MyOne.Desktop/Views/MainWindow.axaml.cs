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

        Application.Current.RequestedThemeVariant = theme switch
        {
            "Light" => ThemeVariant.Light,
            "Dark" => ThemeVariant.Dark,
            _ => ThemeVariant.Default
        };
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        UpdateWindowStateVisuals();
        SizeChanged += (_, _) => UpdateWindowStateVisuals();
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

    private void OnTitleBarPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            BeginMoveDrag(e);
        }
    }

    private void OnTitleBarDoubleTapped(object? sender, TappedEventArgs e) => ToggleMaximize();

    private void OnMinimize(object? sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void OnToggleMaximize(object? sender, RoutedEventArgs e) => ToggleMaximize();

    private void OnClose(object? sender, RoutedEventArgs e) => Hide();

    private void ToggleMaximize()
    {
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        UpdateWindowStateVisuals();
    }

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
    }

    private void OnCardDragOver(object? sender, DragEventArgs e)
    {
        e.DragEffects = e.Data.Contains("myone/item") ? DragDropEffects.Move : DragDropEffects.None;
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
            return;
        }

        _viewModel.MoveItemBefore(source, target);
        e.Handled = true;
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
}
