using System.Text;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace MyOne.Desktop.ViewModels;

/// <summary>一次执行任务及其输出（需求 FR-RUN-02/03）。</summary>
public sealed partial class TaskViewModel : ObservableObject
{
    /// <summary>输出文本的字符上限，超出后丢弃最早的行。</summary>
    private const int MaxChars = 200_000;

    private readonly List<string> _lines = [];
    private readonly DispatcherTimer _flushTimer;
    private int _charCount;
    private int _flushedLineCount = -1;

    public TaskViewModel(string title)
    {
        Title = title;
        _flushTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
        _flushTimer.Tick += (_, _) => Flush();
        _flushTimer.Start();
    }

    /// <summary>任务标识，用于输出标签的 AutomationId。</summary>
    public string Id { get; } = Guid.NewGuid().ToString("N");

    public string Title { get; }

    /// <summary>是否为输出面板当前查看的任务（标签高亮）。</summary>
    [ObservableProperty]
    private bool _isActive;

    /// <summary>完整输出文本，用于只读文本控件（支持选中与复制）。</summary>
    public string OutputText { get; private set; } = string.Empty;

    public CancellationTokenSource Cancellation { get; } = new();

    [ObservableProperty]
    private bool _isRunning = true;

    [ObservableProperty]
    private string _status = "运行中…";

    [ObservableProperty]
    private bool _isFailed;

    public void Append(string line)
    {
        _lines.Add(line);
        _charCount += line.Length + 1;

        while (_charCount > MaxChars && _lines.Count > 1)
        {
            _charCount -= _lines[0].Length + 1;
            _lines.RemoveAt(0);
        }
    }

    /// <summary>任务结束时强制刷新并停止定时器。</summary>
    public void Complete()
    {
        Flush();
        _flushTimer.Stop();
    }

    private void Flush()
    {
        if (_lines.Count == _flushedLineCount)
        {
            return;
        }

        _flushedLineCount = _lines.Count;
        OutputText = string.Join(Environment.NewLine, _lines);
        OnPropertyChanged(nameof(OutputText));
    }

    [RelayCommand]
    private void Cancel()
    {
        if (!Cancellation.IsCancellationRequested)
        {
            Cancellation.Cancel();
        }
    }

    [RelayCommand]
    private void ToggleExpanded() => IsExpanded = !IsExpanded;

    [ObservableProperty]
    private bool _isExpanded = true;

    public event Action? CancelRequested;
}
