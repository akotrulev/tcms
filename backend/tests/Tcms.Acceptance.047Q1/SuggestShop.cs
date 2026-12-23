namespace Tcms.IntegrationTests.Acceptance.CaseMapping;

/// <summary>A seeded test case.</summary>
public sealed record SuggestCase(Guid Id, string Key, string Title);

/// <summary>
/// The cases of TD2's data set W-1: <c>shop[n]</c> is <c>TC-n</c>. 1–6 are of the area <c>Payments</c> (3 is a draft, 6 is
/// deprecated), 7 is of another area and 8 of none.
/// </summary>
public sealed record SuggestShop(IReadOnlyList<SuggestCase> Cases)
{
    public SuggestCase this[int number] => Cases[number - 1];
}
