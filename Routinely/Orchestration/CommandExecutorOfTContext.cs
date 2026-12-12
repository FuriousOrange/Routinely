namespace Routinely.Orchestration;

internal static class CommandExecutor<TContext>
{
    [method: MethodImpl(MethodImplOptions.AggressiveInlining)]
    private struct CommandContext(ref TContext context, CommandDelegate<TContext> action)
    {
        public TContext Context = context;
        public readonly CommandDelegate<TContext> Action = action;
    }

    private class ExecutorQueue()
    {
        public readonly PartitionArray<CommandContext> Items = new();

        public int ReadCursor = 0;

        public int WriteCursor = 0;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Enqueue(ref TContext context, CommandDelegate<TContext> action)
        {
            if (WriteCursor >= Items.Length)
            {
                Items.Expand();
            }

            Items[WriteCursor++] = new CommandContext(ref context, action);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Dequeue()
        {
            ref var item = ref Items.GetRef(ReadCursor++);
            item.Action(ref item.Context);
            item = default;

            if (ReadCursor == WriteCursor)
            {
                ReadCursor = 0;
                WriteCursor = 0;
            }
        }
    }

    private static readonly object Lock = new();

    private static ExecutorQueue[] Queue = new ExecutorQueue[256];

    internal static readonly int Id;

    unsafe static CommandExecutor()
    {
        Id = CommandRouter.RegisterTrampoline(&Execute);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Enqueue(int queueId, ref TContext context, CommandDelegate<TContext> action)
    {
        var queues = Volatile.Read(ref Queue);
        if (queueId >= queues.Length || queues[queueId] == null)
        {
            lock (Lock)
            {
                while (queueId >= Queue.Length)
                {
                    var resized = Queue;
                    Array.Resize(ref resized, Queue.Length * 2);
                    Volatile.Write(ref Queue, resized);
                }

                if (Queue[queueId] == null)
                {
                    Volatile.Write(ref Queue[queueId], new ExecutorQueue());
                }

                queues = Queue;
            }
        }

        queues[queueId].Enqueue(ref context, action);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Execute(ref Command command)
    {
        Volatile.Read(ref Queue)[command.QueueId].Dequeue();
    }
}
