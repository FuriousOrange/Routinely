namespace Routinely.Orchestration;

internal class CommandQueue
{
    private static readonly object Lock = new();

    private static int QueueIdCounter;

    private readonly PartitionArray<Command> items = new();

    private int writeIndex = 0;

    private int readIndex = 0;

    public readonly int Id;

    public static CommandQueue Create()
    {
        return new CommandQueue();
    }

    private CommandQueue()
    {
        lock (Lock)
        {
            Id = QueueIdCounter++;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Enqueue<TContext>(ref TContext context, CommandDelegate<TContext> action)
    {
        CommandExecutor<TContext>.Enqueue(Id, ref context, action);
        Enqueue(new Command(Id, CommandExecutor<TContext>.Id));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Enqueue(Action action)
    {
        CommandExecutor.Enqueue(Id, action);
        Enqueue(new Command(Id, CommandExecutor.Id));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Enqueue(Command command)
    {
        if (writeIndex >= items.Length)
        {
            items.Expand();
        }

        items.SetRef(writeIndex++, ref command);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ref Command Dequeue()
    {
        ref var command = ref items.GetRef(readIndex++);

        if (readIndex == writeIndex)
        {
            readIndex = 0;
            writeIndex = 0;
        }

        return ref command;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Drain()
    {
        unsafe
        {
            while (readIndex < writeIndex)
            {
                ref var command = ref Dequeue();
                CommandRouter.Trampolines![command.CommandId](ref command);
                command = default;
            }
        }
    }
}
