namespace Routinely.Orchestration;

public class RoundRobin<T>(T[] items)
{
    private readonly T[] items = items;

    private int index = 0;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public T Next()
    {
        if(index < items.Length)
        {
            return items[index++];
        }
        else
        {
            index = 0;
            return items[index++];
        }
    }
}
