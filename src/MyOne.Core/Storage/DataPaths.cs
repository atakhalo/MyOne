namespace MyOne.Core.Storage;

/// <summary>数据目录约定（需求 6.2）。</summary>
public sealed class DataPaths
{
    public DataPaths(string root)
    {
        Root = root;
    }

    public string Root { get; }

    public string SettingsFile => Path.Combine(Root, "settings.json");

    public string ItemsFile => Path.Combine(Root, "items.json");

    public string GroupsFile => Path.Combine(Root, "groups.json");

    public string WorkflowsFile => Path.Combine(Root, "workflows.json");

    public string BackupsDirectory => Path.Combine(Root, "backups");

    public string LogsDirectory => Path.Combine(Root, "logs");

    public string PluginsDirectory => Path.Combine(Root, "plugins");

    /// <summary>默认 %APPDATA%\MyOne；指定 --data-dir 时使用指定目录。</summary>
    public static DataPaths Create(string? overrideDirectory)
    {
        if (!string.IsNullOrWhiteSpace(overrideDirectory))
        {
            return new DataPaths(Path.GetFullPath(overrideDirectory));
        }

        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        return new DataPaths(Path.Combine(appData, "MyOne"));
    }
}
