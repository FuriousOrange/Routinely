namespace Routinely.Orchestration;

internal static class CommandRouter
{
    private static readonly object Lock = new();

    internal static int CommandExecutorId;

    unsafe internal static delegate*<ref Command, void>[]? Trampolines;

    unsafe internal static int RegisterTrampoline(delegate*<ref Command, void> trampoline)
    {
        lock (Lock)
        {
            var id = CommandExecutorId++;

            Trampolines ??= new delegate*<ref Command, void>[256];

            while (id >= Trampolines.Length)
            {
                var resized = new delegate*<ref Command, void>[Trampolines.Length * 2];

                for (int i = 0; i < Trampolines.Length; i++)
                    resized[i] = Trampolines[i];

                Trampolines = resized;
            }

            Trampolines[id] = trampoline;

            return id;
        }
    }
}
