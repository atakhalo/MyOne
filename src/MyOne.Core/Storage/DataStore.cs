using MyOne.Core.Models;

namespace MyOne.Core.Storage;

/// <summary>内存中的用户数据与持久化入口。</summary>
public sealed class DataStore
{
    private readonly object _sync = new();

    public DataStore(DataPaths paths)
    {
        Paths = paths;
    }

    public DataPaths Paths { get; }

    public AppSettings Settings { get; private set; } = new();

    public List<Item> Items { get; private set; } = [];

    public List<ItemGroup> Groups { get; private set; } = [];

    public List<Workflow> Workflows { get; private set; } = [];

    public bool IsFirstRun { get; private set; }

    public void Load()
    {
        Directory.CreateDirectory(Paths.Root);
        Directory.CreateDirectory(Paths.BackupsDirectory);
        Directory.CreateDirectory(Paths.LogsDirectory);

        lock (_sync)
        {
            Settings = JsonFile.Read<AppSettings>(Paths.SettingsFile) ?? new AppSettings();
            Items = JsonFile.Read<List<Item>>(Paths.ItemsFile) ?? [];
            Groups = JsonFile.Read<List<ItemGroup>>(Paths.GroupsFile) ?? [];
            Workflows = JsonFile.Read<List<Workflow>>(Paths.WorkflowsFile) ?? [];

            if (Items.Count == 0 && Groups.Count == 0)
            {
                IsFirstRun = true;
                SeedData.Populate(Items, Groups, Workflows);
                SaveItemsLocked();
                SaveGroupsLocked();
                SaveWorkflowsLocked();
            }

            if (!File.Exists(Paths.SettingsFile))
            {
                SaveSettingsLocked();
            }

            // 数据结构迁移：v2 起默认深色主题（界面改版）。
            if (Settings.SchemaVersion < 2)
            {
                Settings.SchemaVersion = 2;

                if (string.IsNullOrWhiteSpace(Settings.Theme) || Settings.Theme == "System")
                {
                    Settings.Theme = "Dark";
                }

                SaveSettingsLocked();
            }
        }
    }

    /// <summary>启动时快照当前数据（需求 FR-DATA-04）。</summary>
    public void Backup()
    {
        try
        {
            var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            var target = Path.Combine(Paths.BackupsDirectory, stamp);
            Directory.CreateDirectory(target);

            foreach (var file in new[] { Paths.SettingsFile, Paths.ItemsFile, Paths.GroupsFile, Paths.WorkflowsFile })
            {
                if (File.Exists(file))
                {
                    File.Copy(file, Path.Combine(target, Path.GetFileName(file)), true);
                }
            }

            PruneBackups(10);
        }
        catch (Exception ex)
        {
            Diag.Log($"备份失败：{ex.Message}");
        }
    }

    public void SaveItems()
    {
        lock (_sync)
        {
            SaveItemsLocked();
        }
    }

    public void SaveGroups()
    {
        lock (_sync)
        {
            SaveGroupsLocked();
        }
    }

    public void SaveWorkflows()
    {
        lock (_sync)
        {
            SaveWorkflowsLocked();
        }
    }

    public void SaveSettings()
    {
        lock (_sync)
        {
            SaveSettingsLocked();
        }
    }

    /// <summary>用编辑后的设置副本替换当前设置。</summary>
    public void ApplySettings(AppSettings settings)
    {
        lock (_sync)
        {
            Settings = settings;
            SaveSettingsLocked();
        }
    }

    public void SaveAll()
    {
        lock (_sync)
        {
            SaveItemsLocked();
            SaveGroupsLocked();
            SaveWorkflowsLocked();
            SaveSettingsLocked();
        }
    }

    private void SaveItemsLocked() => JsonFile.WriteAtomic(Paths.ItemsFile, Items);

    private void SaveGroupsLocked() => JsonFile.WriteAtomic(Paths.GroupsFile, Groups);

    private void SaveWorkflowsLocked() => JsonFile.WriteAtomic(Paths.WorkflowsFile, Workflows);

    private void SaveSettingsLocked() => JsonFile.WriteAtomic(Paths.SettingsFile, Settings);

    private void PruneBackups(int keep)
    {
        if (!Directory.Exists(Paths.BackupsDirectory))
        {
            return;
        }

        var directories = Directory.GetDirectories(Paths.BackupsDirectory)
            .OrderByDescending(Path.GetFileName, StringComparer.Ordinal)
            .Skip(keep)
            .ToList();

        foreach (var directory in directories)
        {
            try
            {
                Directory.Delete(directory, true);
            }
            catch (Exception ex)
            {
                Diag.Log($"清理旧备份失败：{ex.Message}");
            }
        }
    }
}
