using MyOne.Core;

namespace MyOne.Desktop.Services;

/// <summary>单实例：第二个实例通知已有实例显示窗口后退出（需求 FR-HK-05）。</summary>
public sealed class SingleInstanceService : IDisposable
{
    private const string MutexName = "MyOne.SingleInstance.4E6B2C1A";
    private const string EventName = "MyOne.ShowWindow.4E6B2C1A";

    private Mutex? _mutex;
    private EventWaitHandle? _showEvent;
    private CancellationTokenSource? _cancellation;
    private bool _ownsMutex;
    private int _disposed;

    public event Action? ShowRequested;

    /// <summary>返回 true 表示本进程是唯一实例；false 表示应退出。</summary>
    public bool TryAcquire()
    {
        _mutex = new Mutex(true, MutexName, out var created);

        if (!created)
        {
            SignalExistingInstance();
            return false;
        }

        _ownsMutex = true;
        _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, EventName);
        _cancellation = new CancellationTokenSource();

        var token = _cancellation.Token;
        var waitHandle = _showEvent;
        _ = Task.Run(() =>
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    if (waitHandle.WaitOne(TimeSpan.FromMilliseconds(500)))
                    {
                        ShowRequested?.Invoke();
                    }
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
            }
        }, token);

        return true;
    }

    private static void SignalExistingInstance()
    {
        try
        {
            if (EventWaitHandle.TryOpenExisting(EventName, out var handle))
            {
                using (handle)
                {
                    handle.Set();
                }
            }
        }
        catch (Exception ex)
        {
            Diag.Log($"通知已有实例失败：{ex.Message}");
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
        {
            return;
        }

        _cancellation?.Cancel();
        _cancellation?.Dispose();
        _showEvent?.Dispose();

        if (_ownsMutex)
        {
            try
            {
                _mutex?.ReleaseMutex();
            }
            catch (Exception ex)
            {
                Diag.Log($"释放单实例互斥量失败：{ex.Message}");
            }
        }

        _mutex?.Dispose();
    }
}
