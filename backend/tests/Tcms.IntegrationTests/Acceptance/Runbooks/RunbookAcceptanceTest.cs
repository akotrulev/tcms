using Tcms.IntegrationTests.Acceptance.Packs;
using Tcms.IntegrationTests.Acceptance.Stacks;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Runbooks;

/// <summary>
/// The base of Q1's tests (plan 045): plan 044's <see cref="PackEntryTest"/>, so the areas <c>Checkout</c>, <c>Payments</c> and <c>Search</c>,
/// stack <c>Backend</c> with its open release <c>2.4.0</c> and the pack operations. No AI is connected on the shared host: a session is a
/// person, and the assistant is a token the test drives.
/// </summary>
public abstract class RunbookAcceptanceTest : PackEntryTest
{
    protected RunbookClient ManagerRunbooks => RunbooksAs(World.Manager);

    protected RunbookClient MemberRunbooks => RunbooksAs(World.Member);

    /// <summary>The assistant the Member connected: what it saves is written by the Member and by an assistant.</summary>
    protected RunbookClient AssistantRunbooks => RunbooksAs(World.MemberAssistant);

    protected RunbookClient RunbooksAs(StackActor actor)
    {
        ArgumentNullException.ThrowIfNull(actor);
        return new RunbookClient(Api, actor.Token);
    }

    /// <summary>The company's <c>runbook.saved</c> audit rows.</summary>
    protected Task<IReadOnlyList<AuditRow>> RunbookAuditAsync() => Access.AuditRowsAsync(World.Company, "runbook.saved", Cancellation);
}
