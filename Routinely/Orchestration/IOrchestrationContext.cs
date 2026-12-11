namespace Routinely.Orchestration;

public interface IOrchestrationContext
{
    Orchestrator Orchestrator { get; set; }

    Worker[] Workers { get; }

    void RegisterWorker(int index, Worker worker);

    void Configure(Orchestrator orchestrator);
}
