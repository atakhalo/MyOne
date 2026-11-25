namespace MyOne.Core.Models;

/// <summary>应用级设置（见需求 5.10）。</summary>
public sealed class AppSettings
{
    /// <summary>当前数据结构版本，用于迁移。</summary>
    public int SchemaVersion { get; set; } = 1;

    /// <summary>全局热键，格式如 Win+` 或 Ctrl+`。</summary>
    public string HotKey { get; set; } = "Win+`";

    /// <summary>System / Light / Dark。默认深色。</summary>
    public string Theme { get; set; } = "Dark";

    /// <summary>开机自启。</summary>
    public bool AutoStart { get; set; }

    /// <summary>最近选中的条目组 Id。</summary>
    public string? LastGroupId { get; set; }

    /// <summary>主窗口宽度 / 高度 / 位置。</summary>
    public double WindowWidth { get; set; } = 960;

    public double WindowHeight { get; set; } = 640;

    public int LogLevel { get; set; } = 2;

    public AppSettings Clone() => new()
    {
        SchemaVersion = SchemaVersion,
        HotKey = HotKey,
        Theme = Theme,
        AutoStart = AutoStart,
        LastGroupId = LastGroupId,
        WindowWidth = WindowWidth,
        WindowHeight = WindowHeight,
        LogLevel = LogLevel
    };
}
