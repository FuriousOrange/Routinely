namespace Routinely.Orchestration;

internal static class CommandExecutor<TContext>
{
    [method: MethodImpl(MethodImplOptions.AggressiveInlining)]
    private struct CommandContext(ref TContext context, CommandDelegate<TContext> action)
    {
        public TContext Context = context;
        public readonly CommandDelegate<TContext> Action = action;
    }

    [method: MethodImpl(MethodImplOptions.AggressiveInlining)]
    private class ExecutorQueue()
    {
        internal bool Active = true;

        internal readonly PartitionArray<CommandContext> Items = new();

        internal int ReadCursor = 0;

        internal int WriteCursor = 0;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Enqueue(ref TContext context, CommandDelegate<TContext> action)
        {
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

    public static readonly int Id;

    unsafe static CommandExecutor()
    {
        Id = CommandRouter.RegisterTrampoline(&Execute);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Enqueue(int queueId, ref TContext context, CommandDelegate<TContext> action)
    {
        if (queueId >= Queue.Length || Queue[queueId] == null)
        {
            lock (Lock)
            {
                while (queueId >= Queue.Length)
                {
                    Array.Resize(ref Queue, Queue.Length * 2);
                }

                if (Queue[queueId] == null)
                {
                    Queue[queueId] = new ExecutorQueue();
                }
            }
        }

        var queue = Queue[queueId];

        if (queue.WriteCursor >= queue.Items.Length)
        {
            queue.Items.Expand();
        }

        queue.Enqueue(ref context, action);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Execute(ref Command command)
    {
        Queue[command.QueueId].Dequeue();
    }
}