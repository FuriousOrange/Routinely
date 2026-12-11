namespace Routinely.Orchestration;

public class Orchestrator<TContext>
    where TContext : class, IOrchestrationContext
{
    private readonly Orchestrator orchestrator;

    private readonly TContext context;

    public TContext Context
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => context;
    }

    internal Orchestrator(Orchestrator orchestrator, TContext context)
    {
        this.orchestrator = orchestrator;
        this.context = context;

        context.Configure(orchestrator);
        
        for (var i = 0; i < orchestrator.WorkerCount; i++)
        {
            var worker = orchestrator.Workers[i];
            var payload = (i,worker, context);

            worker.Enqueue(ref payload, static (ref (int index, Worker worker, TContext context) payload) =>
            {
                payload.context.RegisterWorker(payload.index, payload.worker);
            });
        }

        orchestrator.Barrier.SignalAndWait();
        orchestrator.Barrier.SignalAndWait();

    }

    public Action CreatePhaseFunction(Action<PhaseFunctionBuilder<TContext>> configure)
    {
        var builder = new PhaseFunctionBuilder<TContext>(context);
        configure(builder);
        var pf = builder.Build();
        return pf.Invoke;
    }
}


public class Orchestrator : IDisposable
{
    public static Orchestrator Create(int workerCount)
        => new(workerCount);

    private readonly CommandQueue @in = CommandQueue.Create();

    internal readonly Worker[] Workers;

    internal readonly Barrier Barrier;

    public int WorkerCount
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => Workers.Length;
    }

    private Orchestrator(int workerCount)
    {
        Barrier = new Barrier(workerCount + 1);

        Workers = new Worker[workerCount];

        for (var i = 0; i < workerCount; i++)
        {
            Workers[i] = new Worker(Barrier);
        }

        Barrier.SignalAndWait();
    }

    public void ForEach(Action<Worker> action)
    {
        for (var i = 0; i < Workers.Length; i++)
        {
            action(Workers[i]);
        }
    }

    public Orchestrator<TContext> Create<TContext>()
        where TContext : class, IOrchestrationContext, new() => new(this, new TContext());

    public Orchestrator<TContext> Create<TContext>(Func<TContext> factory)
        where TContext : class, IOrchestrationContext => new(this, factory());

    public void Enqueue(Action action)
       => Worker.Current.Out.Enqueue(action);

    public void Enqueue<TContext>(ref TContext context, CommandDelegate<TContext> action)
       => Worker.Current.Out.Enqueue(ref context, action);

    public void Dispose()
    {
        GC.SuppressFinalize(this);
        ForEach(static worker => worker.Dispose());
        Barrier.Dispose();
    }
}
