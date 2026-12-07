namespace Routinely.Orchestration;

[method: MethodImpl(MethodImplOptions.AggressiveInlining)]
internal readonly struct Command(int queueId, int commandId)
{
    internal readonly int QueueId = queueId;

    internal readonly int CommandId = commandId;
}

public delegate void CommandDelegate<TContext>(ref TContext item);
