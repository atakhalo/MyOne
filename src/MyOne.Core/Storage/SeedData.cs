using MyOne.Core.Models;

namespace MyOne.Core.Storage;

/// <summary>首次启动的示例数据，帮助用户立即看到可用面板。</summary>
public static class SeedData
{
    public static void Populate(List<Item> items, List<ItemGroup> groups, List<Workflow> workflows)
    {
        var group = new ItemGroup { Name = "开始", Order = 0 };
        groups.Add(group);

        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var downloads = Path.Combine(profile, "Downloads");

        var home = Add(items, group, "用户目录", "folder", new ActionDefinition
        {
            Type = ActionType.Folder,
            Target = profile
        });

        Add(items, group, "文档", "note", new ActionDefinition
        {
            Type = ActionType.Folder,
            Target = Path.Combine(profile, "Documents")
        }, home.Id);

        Add(items, group, "下载", "download", new ActionDefinition
        {
            Type = ActionType.Folder,
            Target = downloads
        }, home.Id);

        Add(items, group, "记事本", "note", new ActionDefinition
        {
            Type = ActionType.Executable,
            Target = "notepad.exe"
        });

        Add(items, group, "任务管理器", "activity", new ActionDefinition
        {
            Type = ActionType.Executable,
            Target = "taskmgr.exe"
        });

        Add(items, group, "GitHub", "globe", new ActionDefinition
        {
            Type = ActionType.Url,
            Target = "https://github.com"
        });

        var workflow = new Workflow
        {
            Name = "每日开工",
            Description = "打开常用位置，按需逐步推进"
        };

        workflow.Steps.Add(new WorkflowStep
        {
            Type = StepType.Item,
            ItemId = home.Id,
            Title = "打开用户目录"
        });

        workflow.Steps.Add(new WorkflowStep
        {
            Type = StepType.Note,
            Title = "今日事项",
            Content = "把每天固定要做的事写在这里，逐步运行并标记完成。"
        });

        workflows.Add(workflow);
    }

    private static Item Add(
        List<Item> items,
        ItemGroup group,
        string title,
        string icon,
        ActionDefinition action,
        string? parentId = null)
    {
        var item = new Item
        {
            Title = title,
            BuiltinIcon = icon,
            Action = action,
            ParentId = parentId
        };

        items.Add(item);

        if (parentId is null)
        {
            group.Entries.Add(new GroupEntry { ItemId = item.Id });
        }

        return item;
    }
}
