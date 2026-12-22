using Tcms.IntegrationTests.Acceptance.Stacks;

namespace Tcms.IntegrationTests.Acceptance.Testing;

/// <summary>
/// The test cases' <c>R-CUT</c>: stack <c>Backend</c> with <c>2.4.0</c> cut and <c>NextReleaseId</c> (<c>2.5.0</c>) open.
/// <c>shop[n]</c> is the key of the cases' <c>STK-n</c>. Eight are for testing (1–5, 8–10); 6 and 7 are sub-tasks of story 5.
/// </summary>
public sealed record StepShop(StackIds Backend, Guid NextReleaseId, IReadOnlyList<string> Keys)
{
    public string this[int number] => Keys[number - 1];

    public string[] Of(params int[] numbers) => numbers.Select(number => this[number]).ToArray();
}

/// <summary>
/// The test cases' <c>R-CUT-FE</c>: stack <c>Frontend</c> with <c>3.1.0</c> cut and <c>NextReleaseId</c> (<c>3.2.0</c>) open, holding
/// the cases' <c>STK-11</c> (<c>Eleven</c>) and <c>STK-12</c> (<c>Twelve</c>).
/// </summary>
public sealed record StepWebShop(StackIds Frontend, Guid NextReleaseId, string Eleven, string Twelve);
