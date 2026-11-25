using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Platform;
using Avalonia.Threading;
using MyOne.Core;
using MyOne.Core.Actions;
using MyOne.Core.Storage;
using MyOne.Desktop.Services;
using MyOne.Desktop.ViewModels;
using MyOne.Desktop.Views;

namespace MyOne.Desktop;

public partial class App : Application
{
    private AppArgs _args = AppArgs.Parse([]);
    private DataStore? _store;
    private SingleInstanceService? _singleInstance;
    private HotKeyService? _hotKeys;
    private TrayIcon? _tray;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop)
        {
            base.OnFrameworkInitializationCompleted();
            return;
        }

        _args = AppArgs.Parse(desktop.Args ?? []);

        // 单实例检查必须早于数据初始化，避免第二个实例并发写配置。
        if (!_args.NoSingleInstance)
        {
            _singleInstance = new SingleInstanceService();

            if (!_singleInstance.TryAcquire())
            {
                Dispatcher.UIThread.Post(() => desktop.Shutdown());
                base.OnFrameworkInitializationCompleted();
                return;
            }
        }

        _store = new DataStore(DataPaths.Create(_args.DataDir));
        _store.Load();
        Diag.Initialize(_store.Paths.LogsDirectory);
        _store.Backup();

        var dialogs = new DialogService();
        var executor = new ActionExecutor(_store.Paths.Root);
        var viewModel = new MainWindowViewModel(_store, executor, dialogs);
        var window = new MainWindow(viewModel);

        dialogs.Attach(window);
        viewModel.Initialize();
        desktop.MainWindow = window;

        window.Opened += (_, _) => OnMainWindowOpened();

        if (_singleInstance is not null)
        {
            _singleInstance.ShowRequested += () => Dispatcher.UIThread.Post(window.ShowAndActivate);
        }

        MainWindow.ApplyTheme(_store.Settings.Theme);
        AutoStartService.Apply(_store.Settings.AutoStart);

        RegisterHotKey(window, viewModel);

        window.TrayAvailable = CreateTray(desktop, window, viewModel);

        if (!window.TrayAvailable)
        {
            viewModel.SetStatusMessage("托盘不可用，关闭窗口将退出程序", true);
        }

        var store = _store;
        viewModel.SettingsChanged += () =>
        {
            MainWindow.ApplyTheme(store.Settings.Theme);
            AutoStartService.Apply(store.Settings.AutoStart);
            RegisterHotKey(window, viewModel);
            viewModel.SetStatusMessage("设置已保存");
        };

        desktop.ShutdownRequested += (_, _) =>
        {
            _hotKeys?.Dispose();
            _hotKeys = null;
            _singleInstance?.Dispose();
            _singleInstance = null;
            _tray?.Dispose();
            _tray = null;

            if (desktop.MainWindow?.DataContext is MainWindowViewModel vm)
            {
                vm.Dispose();
            }
        };

        base.OnFrameworkInitializationCompleted();
    }

    private void RegisterHotKey(MainWindow window, MainWindowViewModel viewModel)
    {
        _hotKeys?.Dispose();
        _hotKeys = null;

        if (_store is null)
        {
            return;
        }

        var service = new HotKeyService();

        if (!service.Register(_store.Settings.HotKey, out var error))
        {
            Diag.Log($"热键注册失败：{error}");
            viewModel.SetStatusMessage($"热键注册失败：{error}");
            service.Dispose();
            return;
        }

        service.Pressed += () => Dispatcher.UIThread.Post(() =>
        {
            if (window.IsVisible && window.IsActive)
            {
                window.Hide();
            }
            else
            {
                window.ShowAndActivate();
            }
        });

        _hotKeys = service;
    }

    private bool CreateTray(
        IClassicDesktopStyleApplicationLifetime desktop,
        MainWindow window,
        MainWindowViewModel viewModel)
    {
        try
        {
            using var stream = AssetLoader.Open(new Uri("avares://MyOne/Assets/myone.ico"));
            _tray = new TrayIcon
            {
                Icon = new WindowIcon(stream),
                ToolTipText = "MyOne",
                IsVisible = true
            };

            var menu = new NativeMenu();
            menu.Add(CreateMenuItem("显示主窗口", window.ShowAndActivate));
            menu.Add(CreateMenuItem("设置", () =>
            {
                window.ShowAndActivate();
                viewModel.OpenSettingsCommand.Execute(null);
            }));
            menu.Add(new NativeMenuItemSeparator());
            menu.Add(CreateMenuItem("退出", () => desktop.Shutdown()));
            _tray.Menu = menu;
            _tray.Clicked += (_, _) => window.ShowAndActivate();
            return true;
        }
        catch (Exception ex)
        {
            Diag.Log($"创建托盘图标失败：{ex.Message}");
            return false;
        }
    }

    private static NativeMenuItem CreateMenuItem(string header, Action action)
    {
        var item = new NativeMenuItem(header);
        item.Click += (_, _) => action();
        return item;
    }

    private void OnMainWindowOpened()
    {
        if (!_args.Dev || _store is null)
        {
            return;
        }

        try
        {
            var directory = _args.ArtifactsDir ?? Path.Combine(_store.Paths.Root, "dev");
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, "ready.txt"), DateTimeOffset.Now.ToString("O"));
            Diag.Log($"开发者模式就绪，标记文件：{Path.Combine(directory, "ready.txt")}");
        }
        catch (Exception ex)
        {
            Diag.Log($"写入就绪标记失败：{ex.Message}");
        }

        if (!string.IsNullOrWhiteSpace(_args.ScriptPath))
        {
            _ = RunScriptAsync(_args.ScriptPath);
        }
        else if (!string.IsNullOrWhiteSpace(_args.ScreenshotPath))
        {
            _ = CaptureScreenshotAsync(_args.ScreenshotPath);
        }
    }

    private async Task RunScriptAsync(string path)
    {
        if (ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop ||
            desktop.MainWindow is not Window window)
        {
            return;
        }

        try
        {
            await Task.Delay(600);
            await DevScriptRunner.RunAsync(window, path);
        }
        catch (Exception ex)
        {
            Diag.Log($"开发脚本失败：{ex}");
        }
        finally
        {
            if (_args.ScreenshotExit)
            {
                desktop.Shutdown();
            }
        }
    }

    private async Task CaptureScreenshotAsync(string path)
    {
        try
        {
            await Task.Delay(900);

            if (ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop ||
                desktop.MainWindow is not MainWindow window)
            {
                return;
            }

            if (string.Equals(_args.ScreenshotView, "workflow", StringComparison.OrdinalIgnoreCase) &&
                window.DataContext is MainWindowViewModel viewModel)
            {
                viewModel.SelectedWorkflow = viewModel.Workflows.FirstOrDefault();
                await Task.Delay(500);
            }

            var fullPath = Path.GetFullPath(path);
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
            CaptureWindow(window, fullPath);
        }
        catch (Exception ex)
        {
            Diag.Log($"截图失败：{ex}");
        }
        finally
        {
            if (_args.ScreenshotExit &&
                ApplicationLifetime is IClassicDesktopStyleApplicationLifetime lifetime)
            {
                lifetime.Shutdown();
            }
        }
    }

    private static void CaptureWindow(Window window, string path)
    {
        var scaling = window.RenderScaling;
        var width = (int)Math.Round(window.Bounds.Width * scaling);
        var height = (int)Math.Round(window.Bounds.Height * scaling);

        if (width <= 0 || height <= 0)
        {
            Diag.Log("截图为空：窗口尺寸无效");
            return;
        }

        using var bitmap = new Avalonia.Media.Imaging.RenderTargetBitmap(
            new PixelSize(width, height),
            new Vector(96 * scaling, 96 * scaling));
        bitmap.Render(window);
        bitmap.Save(path);
        Diag.Log($"截图已保存：{path}（{width}×{height}）");
    }
}
