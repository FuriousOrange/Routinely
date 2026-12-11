using System.Diagnostics.CodeAnalysis;

namespace Routinely.Orchestration;

internal class OrchestrationException : Exception
{
    public OrchestrationException()
        : base(string.Empty)
    {
    }
}

public class Worker : IDisposable
{
    private int disposing = 0;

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

        try
        {
            try
            {
                while (disposing == 0)
                {
                    barrier.SignalAndWait();
                    In.Drain();
                    barrier.SignalAndWait();
                }
            }
            catch (Exception)
            {
                throw new OrchestrationException();
            }
        }
        catch(OrchestrationException)
        {
            // Swallow the exception to prevent it from propagating outside the worker thread.
        }
        finally
        {
            Coroutine.ThreadCleanup();
        }
    }

    public void Enqueue(Action action)
        => In.Enqueue(action);

    public void Enqueue<TContext>(ref TContext context, CommandDelegate<TContext> action)
        => In.Enqueue(ref context, action);

    public void Sync(Action action)
        => Out.Enqueue(action);

    public void Sync<TContext>(ref TContext context, CommandDelegate<TContext> action)
        => Out.Enqueue(ref context, action);

    public void Dispose()
    {
        GC.SuppressFinalize(this);
        Interlocked.Increment(ref disposing);
    }
}