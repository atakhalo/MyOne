using MyOne.Core.Models;
using MyOne.Core.Storage;
using Xunit;

namespace MyOne.Core.Tests;

public sealed class DataStoreTests : IDisposable
{
    private readonly string _root =
        Path.Combine(Path.GetTempPath(), "myone-tests-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void Load_OnEmptyDirectory_SeedsData()
    {
        var store = new DataStore(new DataPaths(_root));
        store.Load();

        Assert.True(store.IsFirstRun);
        Assert.NotEmpty(store.Groups);
        Assert.NotEmpty(store.Items);
        Assert.NotEmpty(store.Workflows);
        Assert.True(File.Exists(Path.Combine(_root, "items.json")));
        Assert.True(File.Exists(Path.Combine(_root, "groups.json")));
        Assert.True(File.Exists(Path.Combine(_root, "workflows.json")));
        Assert.True(File.Exists(Path.Combine(_root, "settings.json")));
    }

    [Fact]
    public void SaveAndReload_RoundTrips()
    {
        var store = new DataStore(new DataPaths(_root));
        store.Load();

        store.Groups.Add(new ItemGroup { Name = "测试组" });
        store.Items.Add(new Item
        {
            Title = "测试条目",
            Tags = ["a", "b"],
            Action = new ActionDefinition { Type = ActionType.Folder, Target = _root }
        });
        store.Workflows.Add(new Workflow
        {
            Name = "测试流程",
            Steps =
            [
                new WorkflowStep { Type = StepType.Note, Title = "说明", Content = "hello" }
            ]
        });
        store.SaveAll();

        var reloaded = new DataStore(new DataPaths(_root));
        reloaded.Load();

        Assert.False(reloaded.IsFirstRun);
        Assert.Contains(reloaded.Groups, group => group.Name == "测试组");

        var workflow = Assert.Single(reloaded.Workflows, candidate => candidate.Name == "测试流程");
        Assert.Single(workflow.Steps);

        var item = Assert.Single(reloaded.Items, candidate => candidate.Title == "测试条目");
        Assert.Equal(ActionType.Folder, item.Action.Type);
        Assert.Equal(["a", "b"], item.Tags);
    }

    [Fact]
    public void Backup_CreatesSnapshot()
    {
        var store = new DataStore(new DataPaths(_root));
        store.Load();
        store.Backup();

        var backups = Directory.GetDirectories(Path.Combine(_root, "backups"));
        Assert.NotEmpty(backups);
        Assert.True(File.Exists(Path.Combine(backups[0], "items.json")));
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
