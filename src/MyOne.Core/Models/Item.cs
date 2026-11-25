namespace MyOne.Core.Models;

/// <summary>面板上的一个可点击条目（见需求 6.1 Item）。</summary>
public sealed class Item
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    public string Title { get; set; } = string.Empty;

    /// <summary>自定义图标文件路径（png / ico / svg）。</summary>
    public string? IconPath { get; set; }

    /// <summary>内置图标名（如 folder、terminal、globe）。为空时自动推断。</summary>
    public string? BuiltinIcon { get; set; }

    public ActionDefinition Action { get; set; } = new();

    public List<string> Tags { get; set; } = [];

    public string? Note { get; set; }

    /// <summary>子条目所属的父条目 Id；空表示顶层条目。</summary>
    public string? ParentId { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.Now;

    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.Now;

    public Item Clone() => new()
    {
        Id = Id,
        Title = Title,
        IconPath = IconPath,
        BuiltinIcon = BuiltinIcon,
        Action = Action.Clone(),
        Tags = [.. Tags],
        Note = Note,
        ParentId = ParentId,
        CreatedAt = CreatedAt,
        UpdatedAt = UpdatedAt
    };
}
