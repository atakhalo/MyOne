using System.Text;

namespace MyOne.Core.Storage;

/// <summary>文本文件读写：保留原编码与 BOM，避免中文脚本被改写后乱码。</summary>
public static class TextFileCodec
{
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    static TextFileCodec()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    public sealed record TextFileContent(string Text, Encoding Encoding, bool HasBom);

    public static TextFileContent Read(string path)
    {
        var bytes = File.ReadAllBytes(path);

        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
        {
            return new TextFileContent(Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3), Encoding.UTF8, true);
        }

        try
        {
            return new TextFileContent(StrictUtf8.GetString(bytes), Encoding.UTF8, false);
        }
        catch (DecoderFallbackException)
        {
            var gbk = Encoding.GetEncoding(936);
            return new TextFileContent(gbk.GetString(bytes), gbk, false);
        }
    }

    public static void Write(string path, string text, Encoding? encoding, bool hasBom)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(path));

        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        encoding ??= Encoding.UTF8;
        var body = encoding.GetBytes(text);

        if (hasBom)
        {
            var preamble = encoding.GetPreamble();
            var combined = new byte[preamble.Length + body.Length];
            preamble.CopyTo(combined, 0);
            body.CopyTo(combined, preamble.Length);
            File.WriteAllBytes(path, combined);
            return;
        }

        File.WriteAllBytes(path, body);
    }
}
