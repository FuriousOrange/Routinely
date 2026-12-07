namespace Routinely.Orchestration;

internal static class CommandExecutor
{
    private class ExecutorQueue()
    {
        public bool Active = true;

        public readonly PartitionArray<Action> Items = new();

        public int ReadCursor = 0;

        public int WriteCursor = 0;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Enqueue(Action action)
        {
            if (WriteCursor >= Items.Length)
            {
                Items.Expand();
            }

            Items[WriteCursor++] = action;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Dequeue()
        {
            ref var item = ref Items.GetRef(ReadCursor++);
            item();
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
    public static void Enqueue(int queueId, Action action)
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

        queue.Enqueue(action);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Execute(ref Command command)
    {
        Queue[command.QueueId].Dequeue();
    }
}