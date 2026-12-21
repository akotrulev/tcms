namespace Tcms.Assist;

/// <summary>A Manager's check that the server agent works: one tool call that names the project (spec AC10).</summary>
internal sealed class AgentCheckJobKind : IAiJobKind
{
    public const string KindName = "agent.check";

    public string Name => KindName;

    public string Title => "Server agent check";

    public IReadOnlyList<string> Tools { get; } = ["tcms_whoami"];

    public string Instructions(AiJobSubject subject)
    {
        ArgumentNullException.ThrowIfNull(subject);
        return $"Call the tcms_whoami tool once, then say in one sentence which account you act as. "
               + $"You are working in the project \"{subject.ProjectName}\": name it in your answer.";
    }

    public Task EndedAsync(AiJobEnd end, CancellationToken cancellationToken) => Task.CompletedTask;
}
