namespace Routinely.Orchestration;

[method: MethodImpl(MethodImplOptions.AggressiveInlining)]
internal readonly struct Command(int queueId, int commandId)
{
    internal readonly int QueueId = queueId;

    internal readonly int CommandId = commandId;
}

public delegate void CommandDelegate<T1>(ref T1 item);

public delegate void CommandDelegate<T1, T2>(ref T1 item1, ref T2 item2)
    where T2 : class, IWorkerContext;
