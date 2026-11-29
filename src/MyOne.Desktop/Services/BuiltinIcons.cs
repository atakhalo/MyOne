using Avalonia.Media;

namespace MyOne.Desktop.Services;

/// <summary>内置线性图标（24×24 描边路径）。</summary>
public static class BuiltinIcons
{
    private static readonly Dictionary<string, string> Paths = new(StringComparer.OrdinalIgnoreCase)
    {
        ["folder"] = "M3 7a2 2 0 0 1 2-2h4l2 2h8a2 2 0 0 1 2 2v9a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z",
        ["note"] = "M7 3h7l4 4v14H7z M14 3v4h4 M10 12h6 M10 16h6",
        ["file"] = "M7 3h7l4 4v14H7z M14 3v4h4",
        ["globe"] = "M12 3a9 9 0 1 0 0 18 9 9 0 0 0 0-18z M3 12h18 M12 3c2.6 2.4 4 5.6 4 9s-1.4 6.6-4 9c-2.6-2.4-4-5.6-4-9s1.4-6.6 4-9z",
        ["download"] = "M12 3v12 M7 10l5 5 5-5 M4 21h16",
        ["activity"] = "M3 12h4l2-6 4 12 2-6h6",
        ["terminal"] = "M4 4h16v16H4z M8 9l3 3-3 3 M13 15h4",
        ["link"] = "M10 14a4 4 0 0 0 6 0l2-2a4 4 0 0 0-6-6l-1 1 M14 10a4 4 0 0 0-6 0l-2 2a4 4 0 0 0 6 6l1-1",
        ["settings"] = "M12 15a3 3 0 1 0 0-6 3 3 0 0 0 0 6z M19 12a7 7 0 0 0-.1-1l2-1.5-2-3.4-2.3 1a7 7 0 0 0-1.7-1L14.5 3h-5l-.4 2.1a7 7 0 0 0-1.7 1l-2.3-1-2 3.4L5.1 11a7 7 0 0 0 0 2l-2 1.5 2 3.4 2.3-1a7 7 0 0 0 1.7 1l.4 2.1h5l.4-2.1a7 7 0 0 0 1.7-1l2.3 1 2-3.4-2-1.5c.1-.3.1-.7.1-1z",
        ["plus"] = "M12 5v14 M5 12h14",
        ["chevron-down"] = "M6 9l6 6 6-6",
        ["grid"] = "M4 4h7v7H4z M13 4h7v7h-7z M4 13h7v7H4z M13 13h7v7h-7z",
        ["brush"] = "M4 20l4-1L19 8l-3-3L5 16z M14 7l3 3",
        ["code"] = "M8 8l-4 4 4 4 M16 8l4 4-4 4",
        ["search"] = "M11 4a7 7 0 1 0 0 14 7 7 0 0 0 0-14z M16 16l4 4",
        ["trash"] = "M4 7h16 M9 7V4h6v3 M6 7l1 14h10l1-14 M10 11v6 M14 11v6",
        ["edit"] = "M4 20h4L20 8l-4-4L4 16z M14 6l4 4",
        ["more"] = "M4.5 12a1.5 1.5 0 1 0 3 0a1.5 1.5 0 1 0 -3 0 M10.5 12a1.5 1.5 0 1 0 3 0a1.5 1.5 0 1 0 -3 0 M16.5 12a1.5 1.5 0 1 0 3 0a1.5 1.5 0 1 0 -3 0",
        ["info"] = "M12 3a9 9 0 1 0 0 18 9 9 0 0 0 0-18z M12 11v6 M12 8h.01",
        ["play"] = "M7 4l13 8-13 8z",
        ["stop"] = "M6 6h12v12H6z",
        ["copy"] = "M8 8h12v12H8z M4 16V4h12",
        ["arrow-up"] = "M12 19V5 M6 11l6-6 6 6",
        ["arrow-down"] = "M12 5v14 M6 13l6 6 6-6"
    };

    public static IReadOnlyCollection<string> Names => Paths.Keys;

    public static Geometry? Get(string? name)
    {
        if (string.IsNullOrWhiteSpace(name) || !Paths.TryGetValue(name, out var data))
        {
            return null;
        }

        try
        {
            return Geometry.Parse(data);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>按动作类型推断默认图标。</summary>
    public static string ForAction(MyOne.Core.Models.ActionType type) => type switch
    {
        MyOne.Core.Models.ActionType.Executable => "play",
        MyOne.Core.Models.ActionType.Script => "terminal",
        MyOne.Core.Models.ActionType.File => "file",
        MyOne.Core.Models.ActionType.Folder => "folder",
        MyOne.Core.Models.ActionType.FolderSet => "folder",
        MyOne.Core.Models.ActionType.Command => "code",
        MyOne.Core.Models.ActionType.CommandSet => "code",
        MyOne.Core.Models.ActionType.Url => "globe",
        _ => "grid"
    };
}
