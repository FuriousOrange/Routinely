
using Routinely;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

const int workersCount = 4;
const int totalItems = 100_000;
const int itemsPerWorker = totalItems / workersCount;

GameOrchestor.ThreadInit(ctx =>
{
    // Init
    var coroutines = new Orchestrated<Coroutine>[totalItems];

    int populated = 0;

    static async Coroutine main()
    {
        while (true)
        {
            await Coroutine.Yield();
        }
    }

    for (var i = 0; i < totalItems; i++)
    {
        var curI = i;
        GameOrchestor.In.Enqueue(ref curI, (ref i) =>
        {

            var context = (coroutines, i);
            GameOrchestor.Context.Worker.In(ref context, (ref ctx) =>
            {
                ctx.coroutines[ctx.i] = main().AsOrchestrated();
                populated++;
            });
        });
    }

    int alive = totalItems;
    var r = new Random();

    ctx.AddPhase(ctx =>
    {
        //if(r.Next(0, 10) != 0)
        //{
        //    return;
        //}

        //if(alive == 0)
        //{
        //    return;
        //}

        //if(populated != totalItems)
        //{
        //    return;
        //}

        //var kill = r.Next(0, alive);
        //var context = coroutines[kill];

        //coroutines[kill] = coroutines[--alive];

        //ctx.Worker.In(ref context, static (ref ctx) => ctx.Orchestrate(static (ref co) =>
        //{
        //    co.Cancel();
        //}));
    });

    ctx.AddWorkers(workersCount, (worker, index) =>
    {
        worker.AddPhase(ctx =>
        {
            Coroutine.ResumeAll();
        });
    });
});

var timer = Stopwatch.StartNew();

while (true)
{
    timer.Start();

    GameOrchestor.Orchestrate();
    //w.SpinOnce(0);
    timer.Stop();


    Console.WriteLine($"Orchestration completed in {((double)timer.ElapsedTicks / Stopwatch.Frequency)} seconds");
    //Console.WriteLine($"Orchestration completed in {((double)timer.ElapsedMilliseconds)} ms");
    timer.Reset();
}


public class GameOrchestor : Orchestrator<GameOrchestor>
{
}

public abstract class Orchestrator<TContext>
    where TContext : Orchestrator<TContext>, new()
{
    private int nextWorkIndex = 0;
    private Barrier barrier;

    private readonly List<Action<TContext>> _phases = new();

    public readonly List<Worker<TContext>> Workers = new();

    [ThreadStatic]
    public static TContext Context;

    [ThreadStatic]
    public static CommandQueue In = CommandQueue.Create();

    public Worker<TContext> Worker
    {
        get
        {
            var worker = Workers[nextWorkIndex++];
            if (nextWorkIndex == Workers.Count)
                nextWorkIndex = 0;

            return worker;
        }
    }

    static Orchestrator()
    {
        ThreadInit();
    }

    [MemberNotNull(nameof(Context), nameof(barrier))]
    internal static void ThreadInit()
    {
        Context = new();
    }

    public static void ThreadInit(Action<TContext> action)
    {
        action(Context);

        if (!Context.Workers.All(w => w.Phases.Count == Context._phases.Count))
        {
            throw new InvalidOperationException("All workers must have the same number of phases as the orchestrator.");
        }

        Context.barrier = new Barrier(Context.Workers.Count + 1);

        foreach (var worker in Context.Workers)
        {
            worker.thread.Start();
        }

        Context.barrier.SignalAndWait();
    }

    public static void Orchestrate()
    {
        var phases = Context._phases;

        In.Drain();

        foreach (var phase in phases)
        {

            Context.barrier.SignalAndWait();
            foreach (var worker in Context.Workers)
            {
                worker.OutQueue.Drain();
            }
            phase(Context);
            Context.barrier.SignalAndWait();
        }
    }

    public void AddWorkers(int count, Action<Worker<TContext>, int> action)
    {
        for (int i = 0; i < count; i++)
        {
            var workerContext = new Worker<TContext>(Context);
            Workers.Add(workerContext);
            action(workerContext, i);

            var t = new Thread(() =>
            {
                Coroutine.ThreadInit();

                WorkerQueue.InQueue = workerContext.InQueue;
                WorkerQueue.OutQueue = workerContext.OutQueue;

                workerContext.Context.barrier.SignalAndWait();

                while (true)
                {
                    foreach (var phase in workerContext.Phases)
                    {
                        workerContext.Context.barrier.SignalAndWait();

                        workerContext.InQueue.Drain();

                        phase(workerContext.Context);

                        workerContext.Context.barrier.SignalAndWait();
                    }
                }
            });

            workerContext.thread = t;
        }
    }

    public void AddPhase(Action<TContext> action)
    {
        _phases.Add(action);
    }
}

public static class WorkerQueue
{
    [ThreadStatic]
    public static CommandQueue? OutQueue;

    [ThreadStatic]
    public static CommandQueue? InQueue;
}

public class Worker<TContext>(TContext context)
    where TContext : Orchestrator<TContext>, new()
{
    internal readonly TContext Context = context;

    internal readonly List<Action<TContext>> Phases = new();

    internal Thread thread;

    internal readonly CommandQueue InQueue = CommandQueue.Create();
    internal readonly CommandQueue OutQueue = CommandQueue.Create();

    public int ExecutedCount = 0;

    public void AddPhase(Action<TContext> action)
    {
        Phases.Add(action);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Out(Action action)
        => OutQueue.Enqueue(action);


    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Out<TState>(ref TState context, CommandDelegate<TState> action)
        => OutQueue.Enqueue(ref context, action);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void In(Action action)
        => InQueue.Enqueue(action);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void In<TState>(ref TState context, CommandDelegate<TState> action)
        => InQueue.Enqueue(ref context, action);

    //internal Orchestrated<TItem, TContext> Orchestrate<TItem>(ref TItem context)
    //    => new(ref context, InQueue, OutQueue);
}

public delegate void OrchestrationAction<TContext>(ref TContext context);

public struct Orchestration<TContext>(ref TContext context, OrchestrationAction<TContext> action)
    : IAsyncStateMachine
{
    private TContext context = context;
    public void MoveNext() => action(ref context);

    public void SetStateMachine(IAsyncStateMachine stateMachine)
    {
        throw new NotImplementedException();
    }
}

public readonly struct Orchestration(Action action)
    : IAsyncStateMachine
{
    public void MoveNext() => action();

    public void SetStateMachine(IAsyncStateMachine stateMachine)
    {
        throw new NotImplementedException();
    }
}

internal struct OrchestrationCommand(OrchestrationQueue<OrchestrationCommand> queue, ref CoroutineStateMachine stateMachine)
{
    private readonly OrchestrationQueue<OrchestrationCommand> queue = queue;
    private readonly CoroutineStateMachine stateMachine = stateMachine;

    unsafe private delegate*<OrchestrationCommand, void> moveNext = &MoveNext;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    unsafe internal static void MoveNext(OrchestrationCommand command)
    {
        command.stateMachine.MoveNext();
        command.moveNext = &Free;
        command.queue.Enqueue(ref command);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static void Free(OrchestrationCommand command)
    {
        command.stateMachine.Free();
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    unsafe internal void MoveNext() => moveNext(this);
}

public class OrchestrationQueue<T> : PartitionArray<T>
{
    public struct QueueDrainer(OrchestrationQueue<T> queue, int item, int length)
    {
        public ref T Current
        {
            get
            {
                return ref queue.GetRef(item++);
            }
        }

        public readonly bool MoveNext()
        {
            return item < length;
        }
    }

    private int items;

    public void Enqueue(ref T item)
    {
        if (items >= Length)
        {
            Expand();
        }

        this[items++] = item;
    }

    public bool TryDequeue(out T item)
    {
        if (items == 0)
        {
            item = default!;
            return false;
        }

        item = this[--items];
        return true;
    }

    public void Clear()
    {
        items = 0;
    }

    public QueueDrainer GetEnumerator() => new(this, 0, items);
}

public struct Orchestrated<TItem>(
    ref TItem item,
    CommandQueue inQueue)
{
    internal struct Payload(
        ref TItem item,
        CommandDelegate<TItem> action,
        CommandQueue inQueue)
    {
        internal TItem item = item;
        internal readonly CommandDelegate<TItem> action = action;
        internal readonly CommandQueue inQueue = inQueue;
    }

    private TItem item = item;
    private readonly CommandQueue inQueue = inQueue;

    public void Orchestrate(CommandDelegate<TItem> action)
    {
        if(inQueue == null)
        {
            return;
        }

        Payload payload = new(ref item, action, inQueue);

        WorkerQueue.OutQueue?.Enqueue(ref payload, static (ref payload) =>
        {
            payload.inQueue.Enqueue(ref payload.item, payload.action);
        });
    }
}

public static class OrchestratedExtensions
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Orchestrated<TItem> AsOrchestrated<TItem>(this TItem item)
        => new(ref item, WorkerQueue.InQueue ?? throw new InvalidOperationException("InQueue is not initialized."));
}
