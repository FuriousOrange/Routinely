namespace Routinely.Orchestration;

public abstract class OrchestrationContext<TWorkerContext> : IOrchestrationContext
    where TWorkerContext : class, IWorkerContext
{
    private RoundRobin<TWorkerContext> NextWorker = null!;

    private TWorkerContext[]? workerContexts;

    private Worker[]? workers;

    Worker[] IOrchestrationContext.Workers => workers!;

    internal Orchestrator Orchestrator { get; set; } = null!;

    Orchestrator IOrchestrationContext.Orchestrator
    {
        get => Orchestrator;
        set => Orchestrator = value;
    }

    public TWorkerContext[] Workers => workerContexts!;

    public abstract TWorkerContext CreateWorkerContext();

    public void Enqueue(Action action)
    {
        var workerContext = NextWorker!.Next();
        var worker = workerContext.Worker;
        worker.Enqueue(action);
    }

    public void Worker(CommandDelegate<TWorkerContext> action)
    {
        var workerContext = NextWorker!.Next();
        var worker = workerContext.Worker;
        worker.Enqueue(ref workerContext, action);
    }

    internal static void Worker(TWorkerContext workerContext, CommandDelegate<TWorkerContext> action)
    {
        var worker = workerContext.Worker;
        worker.Enqueue(ref workerContext, action);
    }

    internal void Worker<T>(ref T item, CommandDelegate<(T Item, TWorkerContext Worker)> action)
    {
        var workerContext = NextWorker.Next();
        var worker = workerContext.Worker;
        var payload = (item, workerContext);
        worker.Enqueue(ref payload, action);
    }

    public void ForEachWorker(CommandDelegate<TWorkerContext> action)
    {
        for (var i = 0; i < workerContexts!.Length; i++)
        {
            var workerContext = workerContexts[i];
            OrchestrationContext<TWorkerContext>.Worker(workerContext, action);
        }
    }

    public void ForEach<TItem, TEnumerable>(ref TEnumerable items, CommandDelegate<TItem, TWorkerContext> action)
        where TEnumerable : IEnumerable<TItem>
    {
        foreach(var item in items)
        {
            var localItem = item;
            var workerContext = NextWorker.Next();
            var worker = workerContext.Worker;
            var payload = (localItem, workerContext, action);
            worker.Enqueue(ref payload, static (ref (TItem item, TWorkerContext workerContext, CommandDelegate<TItem, TWorkerContext> action) payload) => payload.action(ref payload.item, ref payload.workerContext));
        }
    }

    void IOrchestrationContext.RegisterWorker(int index, Worker worker)
    {
        if (Orchestrator == null)
        {
            throw new InvalidOperationException("Orchestrator is not set.");
        }

        if (workerContexts == null)
        {
            throw new InvalidOperationException("Worker contexts are not configured.");
        }

        workerContexts[index] = CreateWorkerContext();
        workerContexts[index].Worker = worker;
    }

    void IOrchestrationContext.Configure(Orchestrator orchestrator)
    {
        Orchestrator = orchestrator;
        workerContexts = new TWorkerContext[orchestrator.WorkerCount];
        NextWorker = new RoundRobin<TWorkerContext>(workerContexts);

        workers = new Worker[Orchestrator.WorkerCount];
        
        for(var i = 0; i < orchestrator.WorkerCount; i++)
        {
            workers[i] = orchestrator.Workers[i];
        }
    }
}
