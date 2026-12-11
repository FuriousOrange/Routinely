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
                var intPtrs = Unsafe.As<IntPtr[]>(Trampolines);
                Array.Resize(ref intPtrs, Trampolines.Length * 2);

                //int length = Trampolines.Length * 2;
                //var newArray = new delegate*<void>[length];

                //// Reinterpret as IntPtr[] since Array.Copy uses generic or object-based checks
                //IntPtr[] src = Unsafe.As<IntPtr[]>(Trampolines);
                //IntPtr[] dst = Unsafe.As<IntPtr[]>(newArray);

                //Array.Copy(src, dst, length);
                //Trampolines = Unsafe.As<delegate*<ref Command, void>[]>(newArray);

                //var resized = new delegate*<ref Command, void>[Trampolines.Length * 2];

                //for (int i = 0; i < Trampolines.Length; i++)
                //    resized[i] = Trampolines[i];

                //Trampolines = resized;
            }

            Trampolines[id] = trampoline;

            return id;
        }
    }
}
