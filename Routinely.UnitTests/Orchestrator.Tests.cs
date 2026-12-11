using Routinely.Orchestration;

namespace Routinely.UnitTests;

[TestClass]
public class OrchestratorTests : OrchestratorTestBase
{
    public class OrchestrationContext : OrchestrationContext<WorkerContext>
    {
        public int ThreadId { get; } = Environment.CurrentManagedThreadId;

        public Random Random { get; } = new Random();
    
        public override WorkerContext CreateWorkerContext()
        {
            return new WorkerContext(Random);
        }
    }

    public class WorkerContext(Random random) : Orchestration.WorkerContext
    {
        public int ThreadId { get; } = Environment.CurrentManagedThreadId;

        public Random Random { get; } = random;

        public int Value { get; set; }

        public List<int> SyncItems { get; } = [];
    }

    [TestMethod]
    public void MyTestMethod()
    {
        // Arrange
        var orch = Orchestrator.Create<OrchestrationContext>();

        var pf = orch.CreatePhaseFunction(builder =>
        {
            builder
            .AddPhase(o => o.ForEachWorker((ref w) => w.Value = 0))
            .AddPhase(o => o.Worker((ref w) => w.Value++))
            .AddPhase(o => o.Worker((ref w) => w.Value++))
            .AddPhase(o => o.Worker((ref w) => w.Value++))
            .AddPhase(o => o.Worker((ref w) => w.Value++));
        });

        // Act
        pf();
 
        // Assert
        orch.Context.ForEachWorker((ref w) => w.Value.Should().Be(1));
    }

    [TestMethod]
    public void PhaseFunction()
    {
        // Arrange
        var orch = Orchestrator.Create<OrchestrationContext>();

        var pf = orch.CreatePhaseFunction(builder =>
        {
            builder
            .AddPhase(o => o.ForEachWorker((ref w) => w.Value = 0))
            .AddPhase(o => o.ForEachWorker((ref w) => w.Value++))
            .AddPhase(o => o.ForEachWorker((ref w) => w.Value++))
            .AddPhase(o => o.ForEachWorker((ref w) => w.Value++))
            .AddPhase(o => o.ForEachWorker((ref w) => w.Value++));
        });

        // Act
        pf();

        // Assert
        orch.Context.ForEachWorker((ref w) => w.Value.Should().Be(4));
    }

    [TestMethod]
    public void MyTestMethod2()
    {
        // Arrange
        var orch = Orchestrator.Create<OrchestrationContext>();
        
        var pf = orch.CreatePhaseFunction(builder =>
        {
            for(var i = 0; i < orch.Context.Orchestrator.WorkerCount ;i++)
            {
                builder.AddPhase(o => o.Worker((ref w) =>
                {
                    var r = w.Random.Next();
                    w.SyncItems.Add(w.ThreadId);
                    w.Sync((ref w) => w.SyncItems.Add(Environment.CurrentManagedThreadId));
                }));
            }
        });

        // Act
        pf();

        // Assert
        foreach(var w in orch.Context.Workers)
        {
            w.SyncItems[0].Should().Be(w.ThreadId);
            w.SyncItems[1].Should().Be(orch.Context.ThreadId);
        }
    }

    [TestMethod]
    public void Gorduz()
    {
        // Arrange
        var orch = Orchestrator.Create<OrchestrationContext>();

        var items = new List<int>()
        {
            1,2,3,4,5,6,7,8,9,10,11,12
        };

        var pf = orch.CreatePhaseFunction(builder =>
        {
            builder.AddPhase(o =>
            {
                o.ForEach(ref items, (ref int item, ref WorkerContext w) =>
                {
                    w.SyncItems.Add(item);
                });
            });
        });

        // Act
        pf();

        orch.Context.Workers.ToList().ForEach(w =>
        {
            w.SyncItems.Clear();
        });
    }
}
