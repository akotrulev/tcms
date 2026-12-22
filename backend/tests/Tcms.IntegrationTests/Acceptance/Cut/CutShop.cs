using Tcms.IntegrationTests.Acceptance.Stacks;

namespace Tcms.IntegrationTests.Acceptance.Cut;

/// <summary>
/// The test cases' <c>R-SHOP</c>: stack <c>Backend</c> with its open release <c>2.4.0</c> and eleven issues. <c>shop[n]</c> is the key of
/// the cases' <c>SHP-n</c>. Seven are for testing (1, 4–9), two are tasks of story 1 (2, 3) and two only target the release (10, 11).
/// </summary>
public sealed record CutShop(StackIds Backend, IReadOnlyList<string> Keys)
{
    public string this[int number] => Keys[number - 1];

    /// <summary>The keys of the cases' <c>SHP-n</c>, in the order asked.</summary>
    public string[] Of(params int[] numbers) => numbers.Select(number => this[number]).ToArray();
}
