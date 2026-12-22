using Tcms.IntegrationTests.Acceptance.Stacks;

namespace Tcms.IntegrationTests.Acceptance.Needs;

/// <summary>
/// The test cases' <c>R-STAGES</c>: four needed Backend tasks and four needing Frontend tasks, each set in the order not in a release,
/// <c>OPEN</c>, <c>CUT</c>, <c>CLOSED</c>. Stages are numbered 0 to 3 in that order.
/// </summary>
public sealed record NeedStages(
    StackIds Backend, StackIds Frontend, Guid BackendCut, Guid BackendClosed, IReadOnlyList<string> Needed, IReadOnlyList<string> Needing);
