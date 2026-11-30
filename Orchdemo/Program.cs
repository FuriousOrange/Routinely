
using Routinely;
using System.Collections;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;

GameOrchestor.ThreadInit(ctx =>
{
    ctx.AddPhase(ctx =>
    {
        //while (ctx.Out.TryDequeue(out var item))
        //{
        //    //Console.WriteLine($"Phase 1 processed item: {item}");
        //}
    });

    //ctx.AddPhase(ctx =>
    //{
    //    //while (ctx.Out.TryDequeue(out var item))
    //    //{
    //    //    //Console.WriteLine($"Phase 2 processed item: {item}");
    //    //}
    //});

    //ctx.AddPhase(ctx =>
    //{
    //    //while (ctx.Out.TryDequeue(out var item))
    //    //{
    //    //    //Console.WriteLine($"Phase 3 processed item: {item}");
    //    //}
    //});

    const int workersCount = 4;
    ctx.AddWorkers(workersCount, (worker, index) =>
    {
        const int totalItems = 500_000;
        const int itemsPerWorker = totalItems / workersCount;
        worker.AddPhase(ctx =>
        {
            for(var i = 0; i < itemsPerWorker; i++)
            {
                worker.Enqueue(static () => { });
                //worker.Enqueue(() => Console.WriteLine($"Worker {index} Phase 1 - Item {i}"));
                //ctx.Out.Enqueue($"Worker {index} Phase 1 - Item {i}");
            }
            //worker.Enqueue(() => { });
            //worker.Enqueue(() => Console.WriteLine($"Worker {index} Phase 1"));
            //ctx.Out.Enqueue($"Worker {index} Phase 1");
        });

        //worker.AddPhase(ctx =>
        //{
        //    for (var i = 0; i < itemsPerWorker; i++)
        //    {
        //        worker.Enqueue(static () => { });
        //        //worker.Enqueue(() => Console.WriteLine($"Worker {index} Phase 1 - Item {i}"));
        //        //ctx.Out.Enqueue($"Worker {index} Phase 1 - Item {i}");
        //    }

        //    //worker.Enqueue(() => { });
        //    //worker.Enqueue(() => Console.WriteLine($"Worker {index} Phase 2"));
        //    //ctx.Out.Enqueue($"Worker {index} Phase 2");
        //});

        //worker.AddPhase(ctx =>
        //{
        //    for (var i = 0; i < itemsPerWorker; i++)
        //    {
        //        worker.Enqueue(static () => { });
        //        //worker.Enqueue(() => Console.WriteLine($"Worker {index} Phase 1 - Item {i}"));
        //        //ctx.Out.Enqueue($"Worker {index} Phase 1 - Item {i}");
        //    }
        //    //worker.Enqueue(() => { });
        //    //worker.Enqueue(() => Console.WriteLine($"Worker {index} Phase 3"));
        //    //ctx.Out.Enqueue($"Worker {index} Phase 3");
        //});
    });
});

var sw = Stopwatch.StartNew();

while (true)
{
    sw.Start();
    GameOrchestor.Orchesestrate();
    sw.Stop();

    Console.WriteLine($"Took {sw.ElapsedMilliseconds} ms");

    sw.Reset();
}

public class GameOrchestor : Orchestrator<GameOrchestor>
{
}

public abstract class Orchestrator<TContext>
    where TContext : Orchestrator<TContext>, new()
{
    private Barrier barrier;

    private readonly List<Action<TContext>> _phases = new();

    private readonly List<Worker<TContext>> _workers = new();

    private readonly OrchestrationQueue<CoroutineStateMachine> _inQueue = new();
    private readonly OrchestrationQueue<CoroutineStateMachine> _outQueue = new();

    [ThreadStatic]
    private static TContext Context;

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

        if (!Context._workers.All(w => w.Phases.Count == Context._phases.Count))
        {
            throw new InvalidOperationException("All workers must have the same number of phases as the orchestrator.");
        }

        Context.barrier = new Barrier(Context._workers.Count + 1);

        foreach (var worker in Context._workers)
        {
            worker.thread.Start();
        }
    }

    public static void Orchesestrate()
    {
        var phases = Context._phases;

        foreach (var phase in phases)
        {
            foreach(var worker in Context._workers)
            {
                int count = 0;
                foreach(ref var orchestration in worker.OutQueue)
                {
                    orchestration.MoveNext();
                    worker.InQueue.Enqueue(ref orchestration);
                    //Console.WriteLine($"Orchestrator processed item: {count++}");
                }

                worker.OutQueue.Clear();
            }
            phase(Context);
            Context.barrier.SignalAndWait();
            Context.barrier.SignalAndWait();
        }
    }

    public void AddWorkers(int count, Action<Worker<TContext>, int> action)
    {
        for (int i = 0; i < count; i++)
        {
            var workerContext = new Worker<TContext>(Context);
            action(workerContext, i);
            _workers.Add(workerContext);

            var t = new Thread(() =>
            {
                while (true)
                {
                    foreach (var phase in workerContext.Phases)
                    {
                        workerContext.Context.barrier.SignalAndWait();
                        foreach(ref var orchestration in workerContext.InQueue)
                        {
                            orchestration.Free();
                        }
                        workerContext.InQueue.Clear();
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

public class Worker<TContext>(TContext context)
    where TContext : Orchestrator<TContext>, new()
{
    internal readonly TContext Context = context;

    internal readonly List<Action<TContext>> Phases = new();

    internal Thread thread;

    internal readonly OrchestrationQueue<CoroutineStateMachine> InQueue = new();
    internal readonly OrchestrationQueue<CoroutineStateMachine> OutQueue = new();
    internal readonly OrchestrationQueue<CoroutineStateMachine> DisposeQueue = new();

    public void AddPhase(Action<TContext> action)
    {
        Phases.Add(action);
    }

    public void Enqueue(Action action)
    {
        var orchestration = new Orchestration(action);
        var stateMachine = CoroutineStateMachine<Orchestration>.CaptureStateMachine(ref orchestration);
        OutQueue.Enqueue(ref stateMachine);
    }

    public void Enqueue<TState>(ref TState context, OrchestrationAction<TState> action)
    {
        var orchestration = new Orchestration<TState>(ref context, action);
        var stateMachine = CoroutineStateMachine<Orchestration<TState>>.CaptureStateMachine(ref orchestration);
        OutQueue.Enqueue(ref stateMachine);
    }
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
        if(items >= Length)
        {
            Expand();
        }

        this[items++] = item;
    }

    public void Clear()
    {
        items = 0;
    }
    
    public QueueDrainer GetEnumerator() => new(this, 0, items);
}
