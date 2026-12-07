using System.Diagnostics.CodeAnalysis;

namespace Routinely.Orchestration;

public class RoundRobin<T>(T[] items)
{
    private int index = 0;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public T Next()
    {
        if(index < items.Length)
        {
            return items[index++];
        }
        else
        {
            index = 0;
            return items[index++];
        }
    }
}

public class Orchestrator
{
    public static Orchestrator Create(int workerCount)
        => new(workerCount);

    private readonly CommandQueue @in = CommandQueue.Create();

    private readonly Worker[] workers;

    private readonly RoundRobin<Worker> roundRobin;

    private readonly List<Action<Orchestrator>> phases = [];

    private readonly Barrier barrier;

    public Worker Worker
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => roundRobin.Next();
    }

    private Orchestrator(int workerCount)
    {
        barrier = new Barrier(workerCount + 1);

        workers = new Worker[workerCount];

        roundRobin = new RoundRobin<Worker>(workers);

        for (var i = 0; i < workerCount; i++)
        {
            workers[i] = new Worker(barrier);
        }

        barrier.SignalAndWait();
    }

    public void Update()
    {
        for(var i = 0; i < workers.Length;i++)
        {
            workers[i].Out.Drain();
        }

        for(var i = 0; i < phases.Count; i++)
        {
            phases[i](this);
            barrier.SignalAndWait();
            barrier.SignalAndWait();
        }
    }

    public Orchestrator AddPhase(Action<Orchestrator> phase)
    {
        phases.Add(phase);
        return this;
    }

    public void Enqueue(Action action)
       => Worker.Current.Out.Enqueue(action);

    public void Enqueue<TContext>(ref TContext context, CommandDelegate<TContext> action)
       => Worker.Current.Out.Enqueue(ref context, action);
}

public class Worker
{
    [ThreadStatic]
    private static Worker? current;

    [NotNull]
    internal static Worker Current
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => current!;
    }

    internal readonly Barrier barrier;

    internal readonly CommandQueue In = CommandQueue.Create();

    internal readonly CommandQueue Out = CommandQueue.Create();

    private readonly Thread thread;

    public Worker(Barrier barrier)
    {
        this.barrier = barrier;

        thread = new Thread(Start);
        thread.Start();
    }

    public void Start()
    {
        Coroutine.ThreadInit();

        current = this;

        barrier.SignalAndWait();

        while(true)
        {
            barrier.SignalAndWait();
            In.Drain();
            barrier.SignalAndWait();
        }

        //Coroutine.ThreadCleanup();
    }

    public void Enqueue(Action action)
        => In.Enqueue(action);

    public void Enqueue<TContext>(ref TContext context, CommandDelegate<TContext> action)
        => In.Enqueue(ref context, action);

    public void Sync(Action action)
        => Out.Enqueue(action);

    public void Sync<TContext>(ref TContext context, CommandDelegate<TContext> action)
        => Out.Enqueue(ref context, action);
}