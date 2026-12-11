namespace Routinely.UnitTests;

using Routinely;

public abstract class CoroutineTestBase
{
    [TestInitialize]
    public void DispatcherInitialize()
    {
        Coroutine.ThreadInit();
    }

    [TestCleanup]
    public void DispatcherCleanup()
    {
        Coroutine.ThreadCleanup();
    }
}
