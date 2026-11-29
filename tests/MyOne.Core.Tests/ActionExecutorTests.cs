using System.Text;
using MyOne.Core.Actions;
using MyOne.Core.Models;
using Xunit;

namespace MyOne.Core.Tests;

public sealed class ActionExecutorTests : IDisposable
{
    private readonly string _root =
        Path.Combine(Path.GetTempPath(), "myone-exec-" + Guid.NewGuid().ToString("N"));

    public ActionExecutorTests()
    {
        Directory.CreateDirectory(_root);
    }

    [Fact]
    public async Task Script_CapturesOutput()
    {
        var script = Path.Combine(_root, "hello.cmd");
        await File.WriteAllTextAsync(script, "@echo off\r\necho hello-myone\r\n");

        var executor = new ActionExecutor(_root);
        var item = new Item
        {
            Title = "hello",
            Action = new ActionDefinition
            {
                Type = ActionType.Script,
                Target = script,
                Encoding = "gbk"
            }
        };

        var lines = new List<string>();
        var result = await executor.ExecuteAsync(item, lines.Add, CancellationToken.None);

        Assert.True(result.Success, result.Message);
        Assert.Contains("hello-myone", result.Output);
        Assert.Contains(lines, line => line.Contains("hello-myone"));
    }

    [Fact]
    public async Task Url_RejectsNonHttpScheme()
    {
        var executor = new ActionExecutor(_root);
        var item = new Item
        {
            Action = new ActionDefinition
            {
                Type = ActionType.Url,
                Target = "file:///C:/windows"
            }
        };

        var result = await executor.ExecuteAsync(item, null, CancellationToken.None);

        Assert.False(result.Success);
        Assert.Contains("http", result.Message);
    }

    [Fact]
    public async Task Script_Utf8ChineseOutput_DecodesCorrectly()
    {
        var script = Path.Combine(_root, "cn-utf8.cmd");
        await File.WriteAllTextAsync(
            script,
            "@echo off\r\nchcp 65001 >nul\r\necho 中文输出测试\r\n",
            new UTF8Encoding(false));

        var executor = new ActionExecutor(_root);
        var item = new Item
        {
            Action = new ActionDefinition
            {
                Type = ActionType.Script,
                Target = script,
                Encoding = "auto"
            }
        };

        var result = await executor.ExecuteAsync(item, null, CancellationToken.None);

        Assert.True(result.Success, result.Message);
        Assert.Contains("中文输出测试", result.Output);
    }

    [Fact]
    public void OutputDecoder_DecodesUtf8AndGbk()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

        var utf8 = Encoding.UTF8.GetBytes("中文输出测试");
        var gbk = Encoding.GetEncoding(936).GetBytes("中文输出测试");

        Assert.Equal("中文输出测试", OutputDecoder.Decode(utf8, "auto"));
        Assert.Equal("中文输出测试", OutputDecoder.Decode(gbk, "auto"));
        Assert.Equal("中文输出测试", OutputDecoder.Decode(gbk, "gbk"));
        Assert.Equal("中文输出测试", OutputDecoder.Decode(utf8, "utf-8"));
    }

    [Fact]
    public async Task Folder_Missing_ReturnsFailure()
    {
        var executor = new ActionExecutor(_root);
        var item = new Item
        {
            Action = new ActionDefinition
            {
                Type = ActionType.Folder,
                Target = Path.Combine(_root, "missing-folder")
            }
        };

        var result = await executor.ExecuteAsync(item, null, CancellationToken.None);

        Assert.False(result.Success);
        Assert.Contains("不存在", result.Message);
    }

    [Fact]
    public async Task CommandSet_RunsSequentially()
    {
        var executor = new ActionExecutor(_root);
        var item = new Item
        {
            Action = new ActionDefinition
            {
                Type = ActionType.CommandSet,
                Commands =
                [
                    new CommandSpec { Executable = "cmd.exe", Arguments = "/c echo one" },
                    new CommandSpec { Executable = "cmd.exe", Arguments = "/c echo two" }
                ]
            }
        };

        var result = await executor.ExecuteAsync(item, null, CancellationToken.None);

        Assert.True(result.Success, result.Message);
        Assert.Contains("one", result.Output);
        Assert.Contains("two", result.Output);
    }

    [Fact]
    public async Task Script_DefaultWorkingDirectory_IsScriptFolder()
    {
        var scripts = Path.Combine(_root, "scripts");
        Directory.CreateDirectory(scripts);
        var script = Path.Combine(scripts, "cwd.cmd");
        await File.WriteAllTextAsync(script, "@echo off\r\necho CWD=%CD%\r\n");

        var executor = new ActionExecutor(_root);
        var item = new Item
        {
            Action = new ActionDefinition
            {
                Type = ActionType.Script,
                Target = script,
                Encoding = "gbk"
            }
        };

        var result = await executor.ExecuteAsync(item, null, CancellationToken.None);

        Assert.True(result.Success, result.Message);
        Assert.Contains(scripts, result.Output, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Command_DefaultWorkingDirectory_IsExecutableFolder()
    {
        var systemDirectory = Environment.GetFolderPath(Environment.SpecialFolder.System);
        var command = Path.Combine(systemDirectory, "cmd.exe");

        if (!File.Exists(command))
        {
            return;
        }

        var executor = new ActionExecutor(_root);
        var item = new Item
        {
            Action = new ActionDefinition
            {
                Type = ActionType.Command,
                Target = command,
                Arguments = "/c echo CWD=%CD%",
                Encoding = "gbk"
            }
        };

        var result = await executor.ExecuteAsync(item, null, CancellationToken.None);

        Assert.True(result.Success, result.Message);
        Assert.Contains(systemDirectory, result.Output, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Executable_DefaultWorkingDirectory_IsTargetFolder()
    {
        var programs = Path.Combine(_root, "programs");
        Directory.CreateDirectory(programs);
        var program = Path.Combine(programs, "cwd.cmd");
        var marker = Path.Combine(_root, "cwd-marker.txt");

        // 模拟 webui-user.bat 这类依赖「当前目录」找同目录文件的脚本。
        await File.WriteAllTextAsync(program, $"@echo off\r\necho %CD%>\"{marker}\"\r\n");

        var executor = new ActionExecutor(_root);
        var item = new Item
        {
            Action = new ActionDefinition
            {
                Type = ActionType.Executable,
                Target = program
            }
        };

        var result = await executor.ExecuteAsync(item, null, CancellationToken.None);

        Assert.True(result.Success, result.Message);

        var observed = await WaitForTextAsync(marker, TimeSpan.FromSeconds(20));
        Assert.Equal(programs, observed.Trim(), ignoreCase: true);
    }

    [Fact]
    public async Task Executable_MissingTarget_ReturnsFailure()
    {
        var executor = new ActionExecutor(_root);
        var item = new Item
        {
            Action = new ActionDefinition
            {
                Type = ActionType.Executable,
                Target = Path.Combine(_root, "missing", "nope.exe")
            }
        };

        var result = await executor.ExecuteAsync(item, null, CancellationToken.None);

        Assert.False(result.Success);
        Assert.Contains("不存在", result.Message);
    }

    /// <summary>等待 Shell 拉起的进程把内容写进文件（UseShellExecute 无法直接等待退出）。</summary>
    private static async Task<string> WaitForTextAsync(string path, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;

        while (DateTime.UtcNow < deadline)
        {
            if (File.Exists(path))
            {
                try
                {
                    var text = await File.ReadAllTextAsync(path);
                    if (text.Length > 0)
                    {
                        return text;
                    }
                }
                catch (IOException)
                {
                    // 文件仍被写入，稍后重试。
                }
            }

            await Task.Delay(100);
        }

        throw new TimeoutException($"等待文件内容超时：{path}");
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
