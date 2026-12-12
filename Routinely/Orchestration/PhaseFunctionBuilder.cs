namespace Routinely.Orchestration;

public class PhaseFunctionBuilder<TContext>(TContext context)
    where TContext : class, IOrchestrationContext
{
    private readonly TContext context = context;
    private readonly List<Action<TContext>> phases = [];

    public TContext Context => context;

    public PhaseFunctionBuilder<TContext> AddPhase(Action<TContext> phase)
    {
        phases.Add(phase);
        return this;
    }

    internal PhaseFunction<TContext> Build()
    {
        return new PhaseFunction<TContext>(context, [.. phases], context.Orchestrator.Barrier);
    }
}
