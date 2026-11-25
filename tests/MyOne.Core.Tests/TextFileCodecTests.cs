using System.Text;
using MyOne.Core.Storage;
using Xunit;

namespace MyOne.Core.Tests;

public sealed class TextFileCodecTests : IDisposable
{
    private readonly string _root =
        Path.Combine(Path.GetTempPath(), "myone-text-" + Guid.NewGuid().ToString("N"));

    public TextFileCodecTests()
    {
        Directory.CreateDirectory(_root);
    }

    [Fact]
    public void RoundTripsUtf8WithoutBom()
    {
        var path = Path.Combine(_root, "a.txt");
        TextFileCodec.Write(path, "中文内容", null, false);

        var content = TextFileCodec.Read(path);

        Assert.Equal("中文内容", content.Text);
        Assert.Equal(Encoding.UTF8.CodePage, content.Encoding.CodePage);
        Assert.False(content.HasBom);
    }

    [Fact]
    public void RoundTripsUtf8WithBom()
    {
        var path = Path.Combine(_root, "a.ps1");
        TextFileCodec.Write(path, "Write-Output 中文", new UTF8Encoding(true), true);

        var content = TextFileCodec.Read(path);

        Assert.Equal("Write-Output 中文", content.Text);
        Assert.True(content.HasBom);
    }

    [Fact]
    public void ReadsGbkFileWithoutCorruption()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var gbk = Encoding.GetEncoding(936);
        var path = Path.Combine(_root, "gbk.txt");
        File.WriteAllBytes(path, gbk.GetBytes("中文内容"));

        var content = TextFileCodec.Read(path);

        Assert.Equal("中文内容", content.Text);
        Assert.Equal(936, content.Encoding.CodePage);
        Assert.False(content.HasBom);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, true);
            }
        }
        catch
        {
            // 测试清理失败不影响结论。
        }
    }
}
