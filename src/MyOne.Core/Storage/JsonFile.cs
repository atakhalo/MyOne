using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MyOne.Core.Storage;

/// <summary>JSON 文件读写：格式化输出、原子写入（需求 FR-DATA-02/03）。</summary>
internal static class JsonFile
{
    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static T? Read<T>(string path) where T : class
    {
        if (!File.Exists(path))
        {
            return null;
        }

        var json = File.ReadAllText(path, Encoding.UTF8);
        return string.IsNullOrWhiteSpace(json) ? null : JsonSerializer.Deserialize<T>(json, Options);
    }

    public static void WriteAtomic<T>(string path, T value)
    {
        var directory = Path.GetDirectoryName(path)!;
        Directory.CreateDirectory(directory);

        var temp = path + ".tmp";
        var json = JsonSerializer.Serialize(value, Options);
        File.WriteAllText(temp, json, new UTF8Encoding(false));

        if (File.Exists(path))
        {
            try
            {
                File.Replace(temp, path, null);
                return;
            }
            catch (IOException)
            {
                // 目标被占用或不支持 Replace 时退化为覆盖写入。
            }
        }

        File.Copy(temp, path, true);
        File.Delete(temp);
    }
}
