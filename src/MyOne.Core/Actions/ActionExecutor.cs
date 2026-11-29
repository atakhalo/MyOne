using System.Diagnostics;
using MyOne.Core.Models;

namespace MyOne.Core.Actions;

/// <summary>把条目主功能翻译为进程启动或 Shell 操作（需求 5.6）。</summary>
public sealed class ActionExecutor
{
    private readonly string _profileRoot;

    public ActionExecutor(string profileRoot)
    {
        _profileRoot = profileRoot;
    }

    public async Task<ExecutionResult> ExecuteAsync(
        Item item,
        Action<string>? onOutput,
        CancellationToken cancellationToken)
    {
        var action = item.Action;

        try
        {
            return action.Type switch
            {
                ActionType.Executable => RunExecutable(action),
                ActionType.Script => await RunScriptAsync(action, onOutput, cancellationToken).ConfigureAwait(false),
                ActionType.File => OpenFile(action),
                ActionType.Folder => OpenFolder(action),
                ActionType.FolderSet => OpenFolderSet(action),
                ActionType.Command => await RunCommandAsync(action, onOutput, cancellationToken).ConfigureAwait(false),
                ActionType.CommandSet => await RunCommandSetAsync(action, onOutput, cancellationToken).ConfigureAwait(false),
                ActionType.Url => OpenUrl(item, action),
                _ => ExecutionResult.Fail("未知的动作类型")
            };
        }
        catch (Exception ex)
        {
            Diag.Log($"执行条目「{item.Title}」失败：{ex}");
            return ExecutionResult.Fail(ex.Message);
        }
    }

    private static ExecutionResult RunExecutable(ActionDefinition action)
    {
        if (string.IsNullOrWhiteSpace(action.Target))
        {
            return ExecutionResult.Fail("未设置程序路径");
        }

        var target = action.Target.Trim().Trim('"');
        if (target.Length == 0)
        {
            return ExecutionResult.Fail("未设置程序路径");
        }

        // 只对「看起来是路径」的目标做存在性检查；像 notepad 这样的纯命令名交给 Shell 按 PATH 解析。
        if (LooksLikePath(target) && !File.Exists(target))
        {
            return ExecutionResult.Fail($"程序不存在：{target}");
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = target,
            Arguments = action.Arguments,
            UseShellExecute = true,
            // 未配置工作目录时回退到程序所在目录：.bat / .cmd 常依赖同目录下的文件，
            // 若继承 MyOne 自身的当前目录，会找不到同目录脚本而瞬间退出。
            WorkingDirectory = ResolveWorkingDirectory(action.WorkingDirectory, target)
        };

        if (action.RunAsAdmin)
        {
            startInfo.Verb = "runas";
        }

        Process.Start(startInfo);
        return ExecutionResult.Ok(action.RunAsAdmin ? "已以管理员身份启动" : "已启动");
    }

    /// <summary>含目录分隔符或盘符的目标按路径处理，纯命令名交给 Shell 解析。</summary>
    private static bool LooksLikePath(string target) =>
        target.Contains('\\') || target.Contains('/') ||
        (target.Length >= 2 && target[1] == ':');

    private static async Task<ExecutionResult> RunScriptAsync(
        ActionDefinition action,
        Action<string>? onOutput,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(action.Target))
        {
            return ExecutionResult.Fail("未设置脚本路径");
        }

        if (!File.Exists(action.Target))
        {
            return ExecutionResult.Fail($"脚本不存在：{action.Target}");
        }

        if (action.RunAsAdmin)
        {
            Diag.Log("脚本条目暂不支持「以管理员身份运行」并要求捕获输出，已忽略该选项。");
        }

        var (fileName, arguments) = ResolveScriptCommand(action);
        var startInfo = new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = arguments,
            WorkingDirectory = ResolveWorkingDirectory(action.WorkingDirectory, action.Target)
        };

        return await ProcessRunner.RunAsync(
            startInfo,
            action.TimeoutSeconds,
            ResolveEncodingName(action),
            onOutput,
            cancellationToken).ConfigureAwait(false);
    }

    private static ExecutionResult OpenFile(ActionDefinition action)
    {
        var path = action.Target;
        if (string.IsNullOrWhiteSpace(path))
        {
            return ExecutionResult.Fail("未设置文件路径");
        }

        if (!File.Exists(path))
        {
            return ExecutionResult.Fail($"文件不存在：{path}");
        }

        if (!string.IsNullOrWhiteSpace(action.OpenWith))
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = action.OpenWith,
                Arguments = $"\"{path}\"",
                UseShellExecute = false
            });
            return ExecutionResult.Ok("已用指定程序打开");
        }

        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        return ExecutionResult.Ok("已打开");
    }

    private static ExecutionResult OpenFolder(ActionDefinition action)
    {
        var path = action.Target;
        if (string.IsNullOrWhiteSpace(path))
        {
            return ExecutionResult.Fail("未设置文件夹路径");
        }

        if (!Directory.Exists(path))
        {
            return ExecutionResult.Fail($"文件夹不存在：{path}");
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = "explorer.exe",
            Arguments = $"\"{path}\"",
            UseShellExecute = true
        });
        return ExecutionResult.Ok("已打开");
    }

    private static ExecutionResult OpenFolderSet(ActionDefinition action)
    {
        var opened = 0;
        var missing = 0;

        foreach (var path in action.Paths.Where(p => !string.IsNullOrWhiteSpace(p)))
        {
            if (!Directory.Exists(path))
            {
                missing++;
                continue;
            }

            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"\"{path}\"",
                UseShellExecute = true
            });
            opened++;
            Thread.Sleep(120);
        }

        if (opened == 0)
        {
            return ExecutionResult.Fail(missing > 0 ? "所有文件夹都不存在" : "未设置文件夹路径");
        }

        return ExecutionResult.Ok(missing > 0 ? $"已打开 {opened} 个文件夹，{missing} 个不存在" : $"已打开 {opened} 个文件夹");
    }

    private static async Task<ExecutionResult> RunCommandAsync(
        ActionDefinition action,
        Action<string>? onOutput,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(action.Target))
        {
            return ExecutionResult.Fail("未设置命令");
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = action.Target,
            Arguments = action.Arguments,
            WorkingDirectory = ResolveWorkingDirectory(action.WorkingDirectory, action.Target)
        };

        if (action.RunAsAdmin)
        {
            return RunWithShell(startInfo, action.RunAsAdmin);
        }

        return await ProcessRunner.RunAsync(
            startInfo,
            action.TimeoutSeconds,
            ResolveEncodingName(action),
            onOutput,
            cancellationToken).ConfigureAwait(false);
    }

    private static async Task<ExecutionResult> RunCommandSetAsync(
        ActionDefinition action,
        Action<string>? onOutput,
        CancellationToken cancellationToken)
    {
        var commands = action.Commands.Where(c => !string.IsNullOrWhiteSpace(c.Executable)).ToList();
        if (commands.Count == 0)
        {
            return ExecutionResult.Fail("未配置命令");
        }

        var output = new System.Text.StringBuilder();
        var stopwatch = Stopwatch.StartNew();
        var failed = false;
        var lastExitCode = 0;

        foreach (var command in commands)
        {
            onOutput?.Invoke($"$ {command.Executable} {command.Arguments}".TrimEnd());

            var startInfo = new ProcessStartInfo
            {
                FileName = command.Executable,
                Arguments = command.Arguments,
                WorkingDirectory = ResolveWorkingDirectory(
                    command.WorkingDirectory ?? action.WorkingDirectory,
                    command.Executable)
            };

            var result = await ProcessRunner.RunAsync(
                startInfo,
                action.TimeoutSeconds,
                "utf-8",
                onOutput,
                cancellationToken).ConfigureAwait(false);

            output.Append(result.Output);
            lastExitCode = result.ExitCode;

            if (!result.Success)
            {
                failed = true;
                break;
            }
        }

        stopwatch.Stop();
        return new ExecutionResult
        {
            Success = !failed,
            ExitCode = lastExitCode,
            Duration = stopwatch.Elapsed,
            Output = output.ToString(),
            Message = failed ? "命令合集执行中断" : "命令合集执行完成"
        };
    }

    private ExecutionResult OpenUrl(Item item, ActionDefinition action)
    {
        var url = action.Target?.Trim();
        if (string.IsNullOrWhiteSpace(url))
        {
            return ExecutionResult.Fail("未设置网址");
        }

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return ExecutionResult.Fail("网址必须以 http:// 或 https:// 开头");
        }

        if (action.UrlMode == UrlOpenMode.Default || string.IsNullOrWhiteSpace(action.Browser))
        {
            if (action.UrlMode != UrlOpenMode.Default)
            {
                Diag.Log("未指定浏览器，回退为系统默认方式。");
            }

            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            return ExecutionResult.Ok("已在浏览器中打开");
        }

        var profile = !string.IsNullOrWhiteSpace(action.ProfileDirectory)
            ? action.ProfileDirectory
            : Path.Combine(_profileRoot, "profiles", item.Id);

        var arguments = action.UrlMode == UrlOpenMode.NewWindow
            ? $"--new-window \"{url}\""
            : $"--user-data-dir=\"{profile}\" \"{url}\"";

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = action.Browser,
                Arguments = arguments,
                UseShellExecute = false
            });

            return ExecutionResult.Ok(action.UrlMode == UrlOpenMode.NewWindow ? "已在新窗口中打开" : "已在独立实例中打开");
        }
        catch (Exception ex)
        {
            Diag.Log($"指定浏览器启动失败，回退系统默认方式：{ex.Message}");
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            return ExecutionResult.Ok("指定浏览器不可用，已用系统默认浏览器打开");
        }
    }

    private static ExecutionResult RunWithShell(ProcessStartInfo startInfo, bool runAsAdmin)
    {
        startInfo.UseShellExecute = true;
        if (runAsAdmin)
        {
            startInfo.Verb = "runas";
        }

        Process.Start(startInfo);
        return ExecutionResult.Ok(runAsAdmin ? "已以管理员身份启动" : "已启动");
    }

    private static (string FileName, string Arguments) ResolveScriptCommand(ActionDefinition action)
    {
        var script = action.Target!;
        var extension = Path.GetExtension(script).ToLowerInvariant();
        var arguments = action.Arguments ?? string.Empty;
        var interpreter = action.Interpreter;

        return extension switch
        {
            ".bat" or ".cmd" => ("cmd.exe", string.IsNullOrWhiteSpace(arguments)
                ? $"/c \"\"{script}\"\""
                : $"/c \"\"{script}\" {arguments}\""),
            ".ps1" => (string.IsNullOrWhiteSpace(interpreter) ? "powershell.exe" : interpreter,
                $"-NoProfile -ExecutionPolicy Bypass -File \"{script}\" {arguments}".TrimEnd()),
            ".py" => (string.IsNullOrWhiteSpace(interpreter) ? "py.exe" : interpreter,
                $"\"{script}\" {arguments}".TrimEnd()),
            _ => (string.IsNullOrWhiteSpace(interpreter) ? script : interpreter, arguments)
        };
    }

    /// <summary>
    /// 解析工作目录：显式配置优先；脚本 / 命令未配置时默认使用目标文件所在目录。
    /// </summary>
    private static string ResolveWorkingDirectory(string? configured, string? target)
    {
        if (!string.IsNullOrWhiteSpace(configured))
        {
            return configured;
        }

        if (string.IsNullOrWhiteSpace(target))
        {
            return string.Empty;
        }

        try
        {
            var directory = Path.GetDirectoryName(target.Trim().Trim('"'));
            return !string.IsNullOrWhiteSpace(directory) && Directory.Exists(directory)
                ? directory
                : string.Empty;
        }
        catch (ArgumentException)
        {
            return string.Empty;
        }
    }

    private static string ResolveEncodingName(ActionDefinition action)
    {
        if (!string.IsNullOrWhiteSpace(action.Encoding) &&
            !string.Equals(action.Encoding, "auto", StringComparison.OrdinalIgnoreCase))
        {
            return action.Encoding;
        }

        // auto：交给 OutputDecoder 逐行探测（UTF-8 严格解码失败则回退 GBK），
        // 不再按扩展名猜测，避免 UTF-8 环境下的中文乱码。
        return "auto";
    }
}
