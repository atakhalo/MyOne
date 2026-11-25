namespace MyOne.Core.Models;

/// <summary>条目组内的一个槽位；IsPlaceholder 为真时表示空占位（需求 Q-13）。</summary>
public sealed class GroupEntry
{
    public string ItemId { get; set; } = string.Empty;

    public bool IsPlaceholder { get; set; }
}

/// <summary>条目组，作为左侧导航的一级入口。</summary>
public sealed class ItemGroup
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    public string Name { get; set; } = string.Empty;

    public string? Icon { get; set; }

    public string? Color { get; set; }

    public int Order { get; set; }

    public List<GroupEntry> Entries { get; set; } = [];
}
