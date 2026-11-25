using System.Text.Json.Serialization;

namespace MyOne.Core.Models;

/// <summary>条目的主功能类型（见需求 5.6 FR-ACT）。</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ActionType>))]
public enum ActionType
{
    /// <summary>运行程序（exe）。</summary>
    Executable,

    /// <summary>运行脚本（bat / cmd / ps1 / py）。</summary>
    Script,

    /// <summary>打开文件（默认程序或指定 exe）。</summary>
    File,

    /// <summary>打开文件夹。</summary>
    Folder,

    /// <summary>文件夹合集。</summary>
    FolderSet,

    /// <summary>命令（指定 exe + 参数）。</summary>
    Command,

    /// <summary>命令合集（顺序执行）。</summary>
    CommandSet,

    /// <summary>打开网址。</summary>
    Url
}

/// <summary>网址打开方式（见需求 FR-ACT-13）。</summary>
[JsonConverter(typeof(JsonStringEnumConverter<UrlOpenMode>))]
public enum UrlOpenMode
{
    /// <summary>交给系统默认浏览器。</summary>
    Default,

    /// <summary>在指定浏览器的新窗口中打开。</summary>
    NewWindow,

    /// <summary>使用独立数据目录启动新实例（多账号并存）。</summary>
    IsolatedProfile
}

/// <summary>命令合集中的单条命令。</summary>
public sealed class CommandSpec
{
    public string Executable { get; set; } = string.Empty;

    public string Arguments { get; set; } = string.Empty;

    public string? WorkingDirectory { get; set; }
}

/// <summary>条目主功能的完整定义。</summary>
public sealed class ActionDefinition
{
    public ActionType Type { get; set; } = ActionType.Executable;

    /// <summary>exe 路径、脚本路径、文件路径、文件夹路径或网址。</summary>
    public string? Target { get; set; }

    public string Arguments { get; set; } = string.Empty;

    public string? WorkingDirectory { get; set; }

    /// <summary>脚本解释器（留空则按扩展名自动探测）。</summary>
    public string? Interpreter { get; set; }

    /// <summary>打开文件时指定的程序（留空用默认程序）。</summary>
    public string? OpenWith { get; set; }

    /// <summary>文件夹合集的路径列表。</summary>
    public List<string> Paths { get; set; } = [];

    /// <summary>命令合集的命令列表。</summary>
    public List<CommandSpec> Commands { get; set; } = [];

    public UrlOpenMode UrlMode { get; set; } = UrlOpenMode.Default;

    /// <summary>网址指定浏览器（新窗口 / 独立实例时必填）。</summary>
    public string? Browser { get; set; }

    /// <summary>独立实例使用的数据目录；留空则使用默认目录。</summary>
    public string? ProfileDirectory { get; set; }

    /// <summary>超时秒数，0 表示不限制。</summary>
    public int TimeoutSeconds { get; set; }

    /// <summary>输出编码：auto / utf-8 / gbk。</summary>
    public string Encoding { get; set; } = "auto";

    /// <summary>是否以管理员身份运行（触发 UAC）。</summary>
    public bool RunAsAdmin { get; set; }

    public ActionDefinition Clone() => new()
    {
        Type = Type,
        Target = Target,
        Arguments = Arguments,
        WorkingDirectory = WorkingDirectory,
        Interpreter = Interpreter,
        OpenWith = OpenWith,
        Paths = [.. Paths],
        Commands = Commands.Select(c => new CommandSpec
        {
            Executable = c.Executable,
            Arguments = c.Arguments,
            WorkingDirectory = c.WorkingDirectory
        }).ToList(),
        UrlMode = UrlMode,
        Browser = Browser,
        ProfileDirectory = ProfileDirectory,
        TimeoutSeconds = TimeoutSeconds,
        Encoding = Encoding,
        RunAsAdmin = RunAsAdmin
    };
}
