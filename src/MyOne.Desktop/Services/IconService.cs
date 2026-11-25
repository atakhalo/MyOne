using Avalonia.Media.Imaging;
using MyOne.Core;
using DrawingBitmap = System.Drawing.Bitmap;
using DrawingIcon = System.Drawing.Icon;

namespace MyOne.Desktop.Services;

/// <summary>图标加载：自定义图片与系统文件图标（需求 FR-ITM-02）。</summary>
public static class IconService
{
    private static readonly Dictionary<string, Bitmap?> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static Bitmap? TryLoadCustom(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return null;
        }

        var key = "custom:" + path;
        if (Cache.TryGetValue(key, out var cached))
        {
            return cached;
        }

        Bitmap? result = null;

        try
        {
            var extension = Path.GetExtension(path).ToLowerInvariant();

            if (extension == ".ico" && OperatingSystem.IsWindows())
            {
                using var icon = new DrawingIcon(path);
                result = ConvertIcon(icon);
            }
            else if (extension is ".png" or ".jpg" or ".jpeg" or ".bmp" or ".gif")
            {
                result = new Bitmap(path);
            }
        }
        catch (Exception ex)
        {
            Diag.Log($"加载图标失败：{path} -> {ex.Message}");
        }

        Cache[key] = result;
        return result;
    }

    public static Bitmap? TryExtractAssociated(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !OperatingSystem.IsWindows() || !File.Exists(path))
        {
            return null;
        }

        var key = "file:" + path;
        if (Cache.TryGetValue(key, out var cached))
        {
            return cached;
        }

        Bitmap? result = null;

        try
        {
            using var icon = DrawingIcon.ExtractAssociatedIcon(path);
            if (icon is not null)
            {
                result = ConvertIcon(icon);
            }
        }
        catch (Exception ex)
        {
            Diag.Log($"提取文件图标失败：{path} -> {ex.Message}");
        }

        Cache[key] = result;
        return result;
    }

    private static Bitmap ConvertIcon(DrawingIcon icon)
    {
        using var bitmap = icon.ToBitmap();
        using var stream = new MemoryStream();
        bitmap.Save(stream, System.Drawing.Imaging.ImageFormat.Png);
        stream.Position = 0;
        return new Bitmap(stream);
    }
}
