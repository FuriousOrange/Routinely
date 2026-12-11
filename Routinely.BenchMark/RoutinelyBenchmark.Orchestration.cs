using BenchmarkDotNet.Attributes;
using Routinely.Orchestration;

namespace Routinely.BenchMark;

public partial class RoutinelyBenchmark
{
    public class BenchmarkOrchestrationContext : OrchestrationContext<BenchmarkWorkerContext>
    {
        public override BenchmarkWorkerContext CreateWorkerContext() => new();
    }

    public class BenchmarkWorkerContext : WorkerContext
    {
    }

    private Orchestrator orchestrator;
    private Orchestrator<BenchmarkOrchestrationContext> ctx;
    private Action orchestratedLifeCycle;

    [GlobalSetup(Target = nameof(Orchestration_ResumeAll))]
    public void Orchestration_Setup()
    {
        orchestrator = Orchestrator.Create(4);
        ctx = orchestrator.Create<BenchmarkOrchestrationContext>();

        orchestratedLifeCycle = ctx.CreatePhaseFunction(builder =>
        {
            builder
            .AddPhase(o => o.ForEachWorker((ref w) =>
            {
                static async Coroutine Work()
                {
                    await Coroutine.Yield();
                }

                for (var i = 0; i < Coroutines / orchestrator.WorkerCount; i++)
                {
                    Work().Forget();
                }
            }))
            .AddPhase(o => o.ForEachWorker((ref w) =>
            {
                Coroutine.ResumeAll();
            }));
        });
    }

    [GlobalCleanup(Target = nameof(Orchestration_ResumeAll))]
    public void Orchestration_Cleanup()
    {
        orchestrator.Dispose();
    }

    [Benchmark]
    public void Orchestration_ResumeAll()
    {
        orchestratedLifeCycle();
    }
}
