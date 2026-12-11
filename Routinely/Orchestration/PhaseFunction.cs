namespace Routinely.Orchestration;

public class PhaseFunction<TContext>
    where TContext : class, IOrchestrationContext
{
    private readonly TContext context;
    private readonly Action<TContext>[] phases;

    private readonly Worker[] workers;
    private readonly Barrier barrier;

    internal PhaseFunction(TContext context, Action<TContext>[] phases, Barrier barrier)
    {
        this.context = context;
        this.phases = phases;
        workers = context.Workers;
        this.barrier = barrier;
    
    }

    public void Invoke()
    {
        for (var i = 0; i < phases.Length; i++)
        {
            phases[i](context);
            barrier.SignalAndWait();
            barrier.SignalAndWait();

            for (var j = 0; j < workers.Length; j++)
            {
                workers[j].Out.Drain();
            }
        }
    }
}
