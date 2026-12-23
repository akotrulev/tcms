namespace Tcms.IntegrationTests.Acceptance.Runbooks;

/// <summary>
/// The check lines of TD2's table W-CL (<c>docs/test-cases/045-runbooks-and-runs.md</c>) with the literal ids computed there. No test
/// computes an id.
/// </summary>
public sealed record RunRdCheck(string Id, string Text)
{
    public static RunRdCheck K1 { get; } = new("fd8f3dcd8c2aaf51", "A refund above 500.00 EUR needs a second approver.");

    public static RunRdCheck K1Signature { get; } = new("9e0d0ee793bf04e8", "A refund above 500.00 EUR needs a second signature.");

    public static RunRdCheck K2 { get; } = new("747a16eb455f62c6", "A refund is refused 31 days after payment.");

    /// <summary>K2 reworded: a line of its own, which no test carries.</summary>
    public static RunRdCheck K2Reworded { get; } = new("76e8755d3ff5a126", "A refund is refused 30 days after payment.");

    public static RunRdCheck K3 { get; } = new("83bc71c8037ea507", "The receipt is sent to the email address of the payer.");

    public static RunRdCheck K4 { get; } = new("ad20d80de13f97a0", "The receipt names the amount and the date.");

    public static RunRdCheck K5 { get; } = new("73cc920a786f2b35", "A failed send is tried again after 10 minutes.");

    public static RunRdCheck K6 { get; } = new("f415c4daacdf764e", "No receipt is sent for a declined payment.");

    public static RunRdCheck K7 { get; } = new("55b3f03a9ed53d76", "The receipt is in the language of the payer.");

    public static RunRdCheck K8 { get; } = new("540df89b08348017", "Staff see the refunds of the last 30 days.");

    public static RunRdCheck K9 { get; } = new("ad080da8f0facbe1", "A refund row opens the payment.");

    public static RunRdCheck K10 { get; } = new("d3c41160902be0c9", "The build restores packages from the cache.");

    public static RunRdCheck K11 { get; } = new("9e415589a20b546b", "The CSV holds one row per payment.");

    public static RunRdCheck K12 { get; } = new("6842e1bbc39c495c", "The amount column uses two decimals.");

    public static RunRdCheck K13 { get; } = new("d823757d5187945d", "A reset link works once.");

    public static RunRdCheck K14 { get; } = new("6052f2dc11798faf", "Sessions older than 30 days are deleted.");

    public static RunRdCheck K15 { get; } = new("5488d962e7012000", "A payout is listed under its day.");

    /// <summary>W-CL's five lines that differ only in marker, case, spacing and closing punctuation: one check, K1's.</summary>
    public static IReadOnlyList<string> K1Variants { get; } =
    [
        "- A refund above 500.00 EUR needs a second approver.",
        "* a refund above 500.00 eur needs a second approver",
        "1. A Refund Above 500.00 EUR Needs A Second Approver;",
        "+ A REFUND ABOVE 500.00 EUR NEEDS A SECOND APPROVER:",
        "- [x] A refund  above 500.00 EUR needs a second   approver",
    ];
}
