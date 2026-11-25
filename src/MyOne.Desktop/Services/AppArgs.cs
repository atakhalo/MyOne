namespace MyOne.Desktop.Services;

/// <summary>命令行参数（需求 FR-DEV-02）。</summary>
public sealed class AppArgs
{
    public bool Dev { get; private init; }

    public string? ScriptPath { get; private init; }

    public string? DataDir { get; private init; }

    public string? ArtifactsDir { get; private init; }

    public bool NoSingleInstance { get; private init; }

    public string? ScreenshotPath { get; private init; }

    public bool ScreenshotExit { get; private init; }

    /// <summary>截图前切换视图：group（默认）或 workflow。</summary>
    public string? ScreenshotView { get; private init; }

    public static AppArgs Parse(string[] args)
    {
        var result = new AppArgs();
        var dev = false;
        var noSingle = false;
        var screenshotExit = false;
        string? script = null;
        string? dataDir = null;
        string? artifacts = null;
        string? screenshot = null;
        string? screenshotView = null;

        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--dev":
                    dev = true;
                    break;
                case "--no-single-instance":
                    noSingle = true;
                    break;
                case "--screenshot-exit":
                    screenshotExit = true;
                    break;
                case "--screenshot-view" when i + 1 < args.Length:
                    screenshotView = args[++i];
                    break;
                case "--script" when i + 1 < args.Length:
                    script = args[++i];
                    break;
                case "--data-dir" when i + 1 < args.Length:
                    dataDir = args[++i];
                    break;
                case "--artifacts" when i + 1 < args.Length:
                    artifacts = args[++i];
                    break;
                case "--screenshot" when i + 1 < args.Length:
                    screenshot = args[++i];
                    break;
            }
        }

        return new AppArgs
        {
            Dev = dev,
            ScriptPath = script,
            DataDir = dataDir,
            ArtifactsDir = artifacts,
            NoSingleInstance = noSingle,
            ScreenshotPath = screenshot,
            ScreenshotExit = screenshotExit,
            ScreenshotView = screenshotView
        };
    }
}
