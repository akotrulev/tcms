using Tcms.IntegrationTests.Acceptance.Stacks;

namespace Tcms.IntegrationTests.Acceptance.Testing;

/// <summary>
/// The test cases' <c>R-CUT</c>: stack <c>Backend</c> with <c>2.4.0</c> cut and <c>NextReleaseId</c> (<c>2.5.0</c>) open.
/// <c>shop[n]</c> is the key of the cases' <c>STK-n</c>. Eight are for testing (1–5, 8–10); 6 and 7 are sub-tasks of story 5.
/// </summary>
public sealed record ReadShop(StackIds Backend, Guid NextReleaseId, IReadOnlyList<string> Keys)
{
    public string this[int number] => Keys[number - 1];

    public string[] Of(params int[] numbers) => numbers.Select(number => this[number]).ToArray();
}
