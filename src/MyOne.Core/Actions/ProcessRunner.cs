using System.Diagnostics;
using System.Text;

namespace MyOne.Core.Actions;

/// <summary>带输出捕获、超时与取消的进程执行器（需求 FR-RUN-02/03）。</summary>
public static class ProcessRunner
{
    public static async Task<ExecutionResult> RunAsync(
        ProcessStartInfo startInfo,
        int timeoutSeconds,
        string encodingName,
        Action<string>? onOutput,
        CancellationToken cancellationToken)
    {
        var output = new StringBuilder();
        var error = new StringBuilder();
        var stopwatch = Stopwatch.StartNew();

        startInfo.UseShellExecute = false;
        startInfo.CreateNoWindow = true;
        startInfo.RedirectStandardOutput = true;
        startInfo.RedirectStandardError = true;

        using var process = new Process { StartInfo = startInfo };

        try
        {
            if (!process.Start())
            {
                return ExecutionResult.Fail("无法启动进程");
            }
        }
        catch (Exception ex)
        {
            Diag.Log($"启动进程失败：{startInfo.FileName} {startInfo.Arguments} -> {ex.Message}");
            return ExecutionResult.Fail($"无法启动：{ex.Message}");
        }

        using var timeoutSource = new CancellationTokenSource();
        if (timeoutSeconds > 0)
        {
            timeoutSource.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));
        }

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutSource.Token);

        // 直接读取原始字节流，逐行判断编码（UTF-8 严格解码失败时回退 GBK），
        // 避免中文 Windows 下 cmd / PowerShell 输出乱码。
        var stdoutTask = PumpBytesAsync(process.StandardOutput.BaseStream, output, onOutput, encodingName, linked.Token);
        var stderrTask = PumpBytesAsync(process.StandardError.BaseStream, error, onOutput, encodingName, linked.Token);

        var canceled = false;
        try
        {
            await process.WaitForExitAsync(linked.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            canceled = true;
            TryKill(process);
            await process.WaitForExitAsync().ConfigureAwait(false);
        }

        try
        {
            await Task.WhenAll(stdoutTask, stderrTask).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // 取消后流可能未正常结束，忽略。
        }

        stopwatch.Stop();

        var timedOut = canceled && !cancellationToken.IsCancellationRequested && timeoutSource.IsCancellationRequested;
        var exitCode = process.HasExited ? process.ExitCode : -1;

        return new ExecutionResult
        {
            Success = !canceled && exitCode == 0,
            Canceled = canceled && cancellationToken.IsCancellationRequested,
            TimedOut = timedOut,
            ExitCode = exitCode,
            Duration = stopwatch.Elapsed,
            Output = output.ToString(),
            Error = error.ToString(),
            Message = timedOut
                ? $"执行超时（{timeoutSeconds} 秒）"
                : canceled && cancellationToken.IsCancellationRequested
                    ? "已取消"
                    : exitCode == 0
                        ? "执行成功"
                        : $"进程退出码 {exitCode}"
        };
    }

    private static async Task PumpBytesAsync(
        Stream stream,
        StringBuilder buffer,
        Action<string>? onOutput,
        string encodingName,
        CancellationToken cancellationToken)
    {
        var chunk = new byte[4096];
        var line = new MemoryStream();

        try
        {
            while (true)
            {
                var read = await stream.ReadAsync(chunk.AsMemory(0, chunk.Length), cancellationToken).ConfigureAwait(false);
                if (read == 0)
                {
                    break;
                }

                var start = 0;
                for (var i = 0; i < read; i++)
                {
                    if (chunk[i] != (byte)'\n')
                    {
                        continue;
                    }

                    line.Write(chunk, start, i - start);
                    EmitLine(line, buffer, onOutput, encodingName);
                    line.SetLength(0);
                    start = i + 1;
                }

                if (start < read)
                {
                    line.Write(chunk, start, read - start);
                }
            }

            if (line.Length > 0)
            {
                EmitLine(line, buffer, onOutput, encodingName);
            }
        }
        catch (OperationCanceledException)
        {
            // 进程被终止后读取结束。
        }
        catch (Exception ex)
        {
            Diag.Log($"读取输出失败：{ex.Message}");
        }
    }

    private static void EmitLine(
        MemoryStream line,
        StringBuilder buffer,
        Action<string>? onOutput,
        string encodingName)
    {
        var bytes = line.GetBuffer().AsSpan(0, (int)line.Length);

        if (bytes.Length > 0 && bytes[^1] == (byte)'\r')
        {
            bytes = bytes[..^1];
        }

        var text = OutputDecoder.Decode(bytes, encodingName);
        buffer.AppendLine(text);
        onOutput?.Invoke(text);
    }

    private static void TryKill(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch (Exception ex)
        {
            Diag.Log($"终止进程失败：{ex.Message}");
        }
    }
}
