using System.Text;

namespace MyOne.Core.Actions;

/// <summary>进程输出解码：auto 模式先尝试 UTF-8 严格解码，失败回退 GBK（需求 FR-ACT-10）。</summary>
public static class OutputDecoder
{
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    static OutputDecoder()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    public static string Decode(ReadOnlySpan<byte> bytes, string? encodingName)
    {
        var name = string.IsNullOrWhiteSpace(encodingName) ? "auto" : encodingName.Trim().ToLowerInvariant();

        switch (name)
        {
            case "utf-8":
            case "utf8":
                return Encoding.UTF8.GetString(bytes);
            case "gbk":
            case "gb2312":
            case "936":
                return Encoding.GetEncoding(936).GetString(bytes);
            default:
                try
                {
                    return StrictUtf8.GetString(bytes);
                }
                catch (DecoderFallbackException)
                {
                    return Encoding.GetEncoding(936).GetString(bytes);
                }
        }
    }
}
