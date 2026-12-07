//using Routinely;
//using System.Buffers.Binary;
//using System.Collections;
//using System.Runtime.CompilerServices;

//public readonly struct Command(int queueId, int commandId)
//{
//    public readonly int QueueId = queueId;
//    public readonly int CommandId = commandId;
//}

//public delegate void CommandDelegate<TContext>(ref TContext item);

//public class CommandQueue
//{
//    private static readonly object Lock = new();

//    private static int QueueIdCounter;

//    private readonly PartitionArray<Command> items = new();

//    private int writeIndex = 0;

//    private int readIndex = 0;

//    public readonly int Id;

//    public static CommandQueue Create()
//    {
//        return new CommandQueue();
//    }

//    private CommandQueue()
//    {
//        lock (Lock)
//        {
//            Id = QueueIdCounter++;
//        }
//    }

//    [MethodImpl(MethodImplOptions.AggressiveInlining)]
//    public void Enqueue<TContext>(ref TContext context, CommandDelegate<TContext> action)
//    {
//        CommandExecutor<TContext>.Enqueue(Id, ref context, action);
//        Enqueue(new Command(Id, CommandExecutor<TContext>.Id));
//    }

//    [MethodImpl(MethodImplOptions.AggressiveInlining)]
//    public void Enqueue(Action action)
//    {
//        CommandExecutor.Enqueue(Id, action);
//        Enqueue(new Command(Id, CommandExecutor.Id));
//    }

//    [MethodImpl(MethodImplOptions.AggressiveInlining)]
//    private void Enqueue(Command command)
//    {
//        if(writeIndex >= items.Length)
//        {
//            items.Expand();
//        }

//        items.SetRef(writeIndex++, ref command);
//    }

//    [MethodImpl(MethodImplOptions.AggressiveInlining)]
//    public ref Command Dequeue()
//    {
//        ref var command = ref items.GetRef(readIndex++);

//        if(readIndex == writeIndex)
//        {
//            readIndex = 0;
//            writeIndex = 0;
//        }

//        return ref command;
//    }

//    [MethodImpl(MethodImplOptions.AggressiveInlining)]
//    public void Drain()
//    {
//        unsafe
//        {
//            while (readIndex < writeIndex)
//            {
//                ref var command = ref Dequeue();
//                CommandRouter.Trampolines![command.CommandId](ref command);
//                command = default;
//            }
//        }
//    }
//}

//public static class CommandRouter
//{
//    private static readonly object Lock = new();

//    internal static int CommandExecutorId;

//    unsafe internal static delegate*<ref Command, void>[]? Trampolines;

//    unsafe public static int RegisterTrampoline(delegate*<ref Command, void> trampoline)
//    {
//        lock (Lock)
//        {
//            var id = CommandExecutorId++;

//            Trampolines ??= new delegate*<ref Command, void>[256];

//            while (id >= Trampolines.Length)
//            {
//                var resized = new delegate*<ref Command, void>[Trampolines.Length * 2];

//                for (int i = 0; i < Trampolines.Length; i++)
//                    resized[i] = Trampolines[i];

//                Trampolines = resized;
//            }

//            Trampolines[id] = trampoline;

//            return id;
//        }
//    }
//}

//public static class CommandExecutor<T>
//{
//    private struct CommandContext(ref T context, CommandDelegate<T> action)
//    {
//        public T Context = context;
//        public readonly CommandDelegate<T> Action = action;
//    }

//    private class ExecutorQueue()
//    {
//        public bool Active = true;

//        public readonly PartitionArray<CommandContext> Items = new();

//        public int ReadCursor = 0;

//        public int WriteCursor = 0;

//        [MethodImpl(MethodImplOptions.AggressiveInlining)]
//        public void Enqueue(ref T context, CommandDelegate<T> action)
//        {
//            Items[WriteCursor++] = new CommandContext(ref context, action);
//        }

//        [MethodImpl(MethodImplOptions.AggressiveInlining)]
//        public void Dequeue()
//        {
//            ref var item = ref Items.GetRef(ReadCursor++);
//            item.Action(ref item.Context);
//            item = default;

//            if (ReadCursor == WriteCursor)
//            {
//                ReadCursor = 0;
//                WriteCursor = 0;
//            }
//        }
//    }

//    private static readonly object Lock = new();

//    private static ExecutorQueue[] Queue = new ExecutorQueue[256];

//    public static readonly int Id;

//    unsafe static CommandExecutor()
//    {
//        Id = CommandRouter.RegisterTrampoline(&Execute);
//    }

//    [MethodImpl(MethodImplOptions.AggressiveInlining)]
//    public static void Enqueue(int queueId, ref T context, CommandDelegate<T> action)
//    {
//        if (queueId >= Queue.Length || Queue[queueId] == null)
//        {
//            lock (Lock)
//            {
//                while (queueId >= Queue.Length)
//                {
//                    Array.Resize(ref Queue, Queue.Length * 2);
//                }

//                if (Queue[queueId] == null)
//                {
//                    Queue[queueId] = new ExecutorQueue();
//                }
//            }
//        }

//        var queue = Queue[queueId];

//        if (queue.WriteCursor >= queue.Items.Length)
//        {
//            queue.Items.Expand();
//        }

//        queue.Enqueue(ref context, action);
//    }

//    [MethodImpl(MethodImplOptions.AggressiveInlining)]
//    public static void Execute(ref Command command)
//    {
//        Queue[command.QueueId].Dequeue();
//    }
//}

//public static class CommandExecutor
//{
//    private class ExecutorQueue()
//    {
//        public bool Active = true;

//        public readonly PartitionArray<Action> Items = new();

//        public int ReadCursor = 0;

//        public int WriteCursor = 0;

//        [MethodImpl(MethodImplOptions.AggressiveInlining)]
//        public void Enqueue(Action action)
//        {
//            if (WriteCursor >= Items.Length)
//            {
//                Items.Expand();
//            }

//            Items[WriteCursor++] = action;
//        }

//        [MethodImpl(MethodImplOptions.AggressiveInlining)]
//        public void Dequeue()
//        {
//            ref var item = ref Items.GetRef(ReadCursor++);
//            item();
//            item = default;

//            if (ReadCursor == WriteCursor)
//            {
//                ReadCursor = 0;
//                WriteCursor = 0;
//            }
//        }
//    }

//    private static readonly object Lock = new();

//    private static ExecutorQueue[] Queue = new ExecutorQueue[256];

//    public static readonly int Id;

//    unsafe static CommandExecutor()
//    {
//        Id = CommandRouter.RegisterTrampoline(&Execute);
//    }

//    [MethodImpl(MethodImplOptions.AggressiveInlining)]
//    public static void Enqueue(int queueId, Action action)
//    {
//        if (queueId >= Queue.Length || Queue[queueId] == null)
//        {
//            lock (Lock)
//            {
//                while (queueId >= Queue.Length)
//                {
//                    Array.Resize(ref Queue, Queue.Length * 2);
//                }


//                if (Queue[queueId] == null)
//                {
//                    Queue[queueId] = new ExecutorQueue();
//                }
//            }
//        }

//        var queue = Queue[queueId];

//        queue.Enqueue(action);
//    }

//    [MethodImpl(MethodImplOptions.AggressiveInlining)]
//    public static void Execute(ref Command command)
//    {
//        Queue[command.QueueId].Dequeue();
//    }
//}