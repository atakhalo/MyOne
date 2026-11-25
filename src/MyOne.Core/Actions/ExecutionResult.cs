namespace MyOne.Core.Actions;

/// <summary>动作执行结果（需求 FR-ACT-08）。</summary>
public sealed class ExecutionResult
{
    public bool Success { get; init; }

    public bool Canceled { get; init; }

    public bool TimedOut { get; init; }

    public int ExitCode { get; init; }

    public TimeSpan Duration { get; init; }

    public string Output { get; init; } = string.Empty;

    public string Error { get; init; } = string.Empty;

    /// <summary>面向用户的简短说明，例如「已启动」「进程退出码 1」。</summary>
    public string? Message { get; init; }

    public static ExecutionResult Ok(string message, TimeSpan? duration = null) => new()
    {
        Success = true,
        Message = message,
        Duration = duration ?? TimeSpan.Zero
    };

    public static ExecutionResult Fail(string message, string? error = null, TimeSpan? duration = null) => new()
    {
        Success = false,
        Message = message,
        Error = error ?? string.Empty,
        Duration = duration ?? TimeSpan.Zero
    };
}
