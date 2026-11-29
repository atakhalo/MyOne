using MyOne.Core.Models;
using MyOne.Core.Storage;
using Xunit;

namespace MyOne.Core.Tests;

public sealed class WorkflowModelTests : IDisposable
{
    private readonly string _root =
        Path.Combine(Path.GetTempPath(), "myone-workflow-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void Clone_KeepsEmbeddedItemAndNoteTarget()
    {
        var step = new WorkflowStep
        {
            Type = StepType.Item,
            EmbeddedItem = new Item
            {
                Title = "内嵌目录",
                Action = new ActionDefinition { Type = ActionType.Folder, Target = _root }
            },
            NoteStepId = "host-1",
            Collapsed = true
        };

        var clone = step.Clone();

        Assert.NotNull(clone.EmbeddedItem);
        Assert.Equal("内嵌目录", clone.EmbeddedItem!.Title);
        Assert.Equal(ActionType.Folder, clone.EmbeddedItem.Action.Type);
        Assert.Equal(_root, clone.EmbeddedItem.Action.Target);
        Assert.Equal("host-1", clone.NoteStepId);
        Assert.True(clone.Collapsed);

        // 克隆是深拷贝：改副本不影响原步骤。
        clone.EmbeddedItem.Title = "改过的名字";
        Assert.Equal("内嵌目录", step.EmbeddedItem!.Title);
    }

    [Fact]
    public void SaveAndReload_KeepsEmbeddedItemAndNoteAssociation()
    {
        var hostId = "step-host";

        var store = new DataStore(new DataPaths(_root));
        store.Load();

        store.Workflows.Add(new Workflow
        {
            Name = "内嵌条目流程",
            Steps =
            [
                new WorkflowStep
                {
                    Id = hostId,
                    Type = StepType.Item,
                    EmbeddedItem = new Item
                    {
                        Title = "内嵌脚本",
                        Action = new ActionDefinition
                        {
                            Type = ActionType.Script,
                            Target = Path.Combine(_root, "run.ps1")
                        }
                    }
                },
                new WorkflowStep
                {
                    Type = StepType.Note,
                    NoteStepId = hostId,
                    Content = "关联说明"
                },
                new WorkflowStep
                {
                    Type = StepType.Note,
                    Content = "独立说明"
                }
            ]
        });
        store.SaveWorkflows();

        var reloaded = new DataStore(new DataPaths(_root));
        reloaded.Load();

        var workflow = Assert.Single(reloaded.Workflows, candidate => candidate.Name == "内嵌条目流程");
        Assert.Equal(3, workflow.Steps.Count);

        Assert.Equal("内嵌脚本", workflow.Steps[0].EmbeddedItem?.Title);
        Assert.Equal(ActionType.Script, workflow.Steps[0].EmbeddedItem?.Action.Type);
        Assert.Null(workflow.Steps[0].ItemId);

        Assert.Equal(hostId, workflow.Steps[1].NoteStepId);
        Assert.Equal("关联说明", workflow.Steps[1].Content);
        Assert.Null(workflow.Steps[2].NoteStepId);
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
            // 清理失败不影响结论。
        }
    }
}
