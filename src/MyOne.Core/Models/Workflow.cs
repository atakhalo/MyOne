using System.Text.Json.Serialization;

namespace MyOne.Core.Models;

/// <summary>流程步骤类型（需求 FR-FLW-03）。</summary>
[JsonConverter(typeof(JsonStringEnumConverter<StepType>))]
public enum StepType
{
    /// <summary>调用现有条目。</summary>
    Item,

    /// <summary>说明 / 注释（Markdown 纯文本）。</summary>
    Note,

    /// <summary>内嵌脚本（cmd / PowerShell）。</summary>
    Script,

    /// <summary>按文件嵌入的脚本（.ps1 / .bat / .cmd），内容可编辑并写回文件。</summary>
    ScriptFile,

    /// <summary>关联的文本文件（可编辑保存）。</summary>
    TextFile
}

/// <summary>步骤执行状态（需求 FR-FLW-05）。</summary>
[JsonConverter(typeof(JsonStringEnumConverter<StepStatus>))]
public enum StepStatus
{
    Pending,
    Running,
    Done,
    Failed,
    Skipped
}

/// <summary>流程中的一步。</summary>
public sealed class WorkflowStep
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    public StepType Type { get; set; } = StepType.Item;

    /// <summary>Type = Item 时引用的条目 Id。</summary>
    public string? ItemId { get; set; }

    /// <summary>
    /// Type = Item 且没有引用条目列表时使用的「流程内嵌条目」：
    /// 只属于这一步，不进入条目 / 条目组，随 workflows.json 一起保存。
    /// </summary>
    public Item? EmbeddedItem { get; set; }

    /// <summary>说明步骤关联到的步骤 Id；为空表示独立说明（单独成块显示）。</summary>
    public string? NoteStepId { get; set; }

    public string? Title { get; set; }

    /// <summary>Note 的正文，或 Script 的脚本文本。</summary>
    public string? Content { get; set; }

    /// <summary>Script 的解释器：cmd 或 powershell。</summary>
    public string? Interpreter { get; set; }

    /// <summary>TextFile 关联的文件路径。</summary>
    public string? FilePath { get; set; }

    public StepStatus Status { get; set; } = StepStatus.Pending;

    /// <summary>详情（内嵌编辑区 / 关联说明 / 输出）是否折叠。</summary>
    public bool Collapsed { get; set; }

    public DateTimeOffset? CompletedAt { get; set; }

    public WorkflowStep Clone() => new()
    {
        Id = Id,
        Type = Type,
        ItemId = ItemId,
        EmbeddedItem = EmbeddedItem?.Clone(),
        NoteStepId = NoteStepId,
        Title = Title,
        Content = Content,
        Interpreter = Interpreter,
        FilePath = FilePath,
        Status = Status,
        Collapsed = Collapsed,
        CompletedAt = CompletedAt
    };
}

/// <summary>由多个步骤组成的、由用户逐个推进的流程（需求 5.8）。</summary>
public sealed class Workflow
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    public List<WorkflowStep> Steps { get; set; } = [];

    public DateTimeOffset? LastRunAt { get; set; }
}
