namespace Tcms.IntegrationTests.Acceptance.Runbooks;

/// <summary>
/// The cases' <c>CUT</c> and <c>BOOK</c> (TD2): <paramref name="Keys"/> are the keys of <c>DPT-1</c> to <c>DPT-12</c> in that order, so
/// <c>shop[5]</c> is <c>DPT-5</c>. <paramref name="Tests"/> holds the runbook tests' ids under the cases' names, <c>T1</c> to <c>T9</c> of
/// Payments and those a test adds. <paramref name="NextRelease"/> is Backend's open release after the cut.
/// </summary>
public sealed record RunFinShop(
    IReadOnlyList<string> Keys, Guid Accounts, Guid NextRelease, IReadOnlyDictionary<string, Guid> Tests)
{
    public string this[int number] => Keys[number - 1];
}
