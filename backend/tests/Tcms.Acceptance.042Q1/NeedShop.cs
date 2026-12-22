using Tcms.IntegrationTests.Acceptance.Stacks;

namespace Tcms.IntegrationTests.Acceptance.Needs;

/// <summary>
/// The test cases' <c>R-NEEDS</c>: stacks <c>Backend</c> (open <c>2.5.0</c>), <c>Frontend</c> (open <c>3.1.0</c>) and <c>Mobile</c>
/// (open <c>1.4.0</c>) with eleven issues and no needs. <c>shop[n]</c> is the key of the cases' <c>SHP-n</c>. SHP-4 is the task of the
/// story SHP-3; SHP-7 has a stack and no release; SHP-9 is an epic; SHP-10 has neither stack nor release.
/// </summary>
public sealed record NeedShop(StackIds Backend, StackIds Frontend, StackIds Mobile, IReadOnlyList<string> Keys)
{
    public string this[int number] => Keys[number - 1];

    /// <summary>The keys of the cases' <c>SHP-n</c>, in the order asked.</summary>
    public string[] Of(params int[] numbers) => numbers.Select(number => this[number]).ToArray();
}
