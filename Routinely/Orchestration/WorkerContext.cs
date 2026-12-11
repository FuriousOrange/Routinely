namespace Routinely.Orchestration;

public abstract class WorkerContext : IWorkerContext
{

    Worker IWorkerContext.Worker { get; set; } = null!;  
}

public static class WorkerContextExtensions
{
    public static void Sync<TWorkerContext>(this TWorkerContext workerContext, Action action)
        where TWorkerContext : class, IWorkerContext 
        => workerContext.Worker.Sync(action);

    public static void Sync<TWorkerContext>(this TWorkerContext workerContext, CommandDelegate<TWorkerContext> action)
        where TWorkerContext : class, IWorkerContext
        => workerContext.Worker.Sync(ref workerContext, action);

    public static void Sync<T, TWorkerContext>(this TWorkerContext workerContext, ref T item, CommandDelegate<T, TWorkerContext> action)
        where TWorkerContext : class, IWorkerContext
    {
        var payload = (item, workerContext, action);
        workerContext.Worker.Sync(
            ref payload, 
            static (ref (T Item, TWorkerContext Worker, CommandDelegate<T, TWorkerContext> Action) p) 
                => p.Action(ref p.Item, ref p.Worker));
    }

    public static void Enqueue<T, TWorkerContext>(this TWorkerContext workerContext, ref T item, CommandDelegate<T, TWorkerContext> action)
        where TWorkerContext : class, IWorkerContext
    {
        var payload = (item, workerContext, action);
        workerContext.Worker.Enqueue(
            ref payload,
            static (ref (T Item, TWorkerContext Worker, CommandDelegate<T, TWorkerContext> Action) p)
                => p.Action(ref p.Item, ref p.Worker));
    }
}