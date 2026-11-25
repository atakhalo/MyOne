using System.Diagnostics;

namespace MyOne.Core;

/// <summary>轻量日志：写控制台并落到 logs 目录（需求 NFR-10）。</summary>
public static class Diag
{
    private static readonly object Sync = new();
    private static string? _logDirectory;

    public static void Initialize(string? logDirectory)
    {
        _logDirectory = logDirectory;
    }

    public static void Log(string message)
    {
        var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {message}";
        Debug.WriteLine(line);

        if (string.IsNullOrEmpty(_logDirectory))
        {
            return;
        }

        try
        {
            lock (Sync)
            {
                Directory.CreateDirectory(_logDirectory);
                var file = Path.Combine(_logDirectory, $"myone-{DateTime.Now:yyyyMMdd}.log");
                File.AppendAllText(file, line + Environment.NewLine);
            }
        }
        catch
        {
            // 日志失败不影响主流程。
        }
    }
}
