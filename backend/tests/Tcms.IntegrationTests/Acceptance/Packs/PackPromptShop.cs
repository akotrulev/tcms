namespace Tcms.IntegrationTests.Acceptance.Packs;

/// <summary>
/// The issues of the test cases' <c>PAK</c> data set by what they are, with the cases' numbers: <paramref name="Refund"/> (1, a story) and
/// <paramref name="Receipt"/> (2, needs <paramref name="Button"/>), <paramref name="StaffList"/> (3), <paramref name="Cache"/> (4) and
/// <paramref name="Export"/> (5) in Payments, which the limit of 2 splits into three parts; <paramref name="Password"/> (6) in Accounts;
/// <paramref name="Sessions"/> (7) in no area; <paramref name="Button"/> (8), a Frontend task not done; <paramref name="Endpoint"/> (10),
/// the story's task. The cases' epic (9) is not filed: the split orders these issues the same without it.
/// </summary>
public sealed record PackPromptShop(
    string Refund,
    string Receipt,
    string StaffList,
    string Cache,
    string Export,
    string Password,
    string Sessions,
    string Button,
    string Endpoint);
