using Routinely.Orchestration;

namespace Routinely.UnitTests;

public abstract class OrchestratorTestBase : CoroutineTestBase
{
    public class OrchestrationTestContext
    {
    }

    public  OrchestrationTestContext Context { get; private set; }

    public Orchestrator Orchestrator { get; private set; }

    [TestInitialize]
    public void TestInitialize()
    {
        Orchestrator = Orchestrator.Create(4);
    }

    [TestCleanup]
    public void TestCleanup()
    {
        Orchestrator.Dispose();
    }
}
