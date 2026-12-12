namespace Routinely.Orchestration;

internal static class CommandRouter
{
    private static readonly object Lock = new();

    internal static int CommandExecutorId;

    unsafe internal static delegate*<ref Command, void>[] Trampolines = null!;

    unsafe internal static int RegisterTrampoline(delegate*<ref Command, void> trampoline)
    {
        lock (Lock)
        {
            var id = CommandExecutorId++;

            var current = Trampolines ?? new delegate*<ref Command, void>[256];

            if (id >= current.Length)
            {
                var intPtrs = Unsafe.As<IntPtr[]>(current);

                Array.Resize(ref intPtrs, current.Length * 2);

                current = Unsafe.As<delegate*<ref Command, void>[]>(intPtrs);
            }

            current[id] = trampoline;

            Volatile.Write(ref Trampolines, current);

            return id;
        }
    }
}
