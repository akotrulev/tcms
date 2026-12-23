using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Acceptance.Runbooks;

/// <summary>
/// Two check lines of TD2's table W-CL (<c>docs/test-cases/045-runbooks-and-runs.md</c>) with the literal ids computed there: K1 and K2.
/// </summary>
public sealed record RunbookCheck(string Id, string Text)
{
    public static RunbookCheck SecondApprover { get; } = new("fd8f3dcd8c2aaf51", "A refund above 500.00 EUR needs a second approver.");

    public static RunbookCheck LateRefusal { get; } = new("747a16eb455f62c6", "A refund is refused 31 days after payment.");

    /// <summary>The carry of this line on <paramref name="issueKey"/> as a read answers it.</summary>
    public CarriedCheck CarriedBy(string issueKey) => new(checkId: Id, checkText: Text, issueKey: issueKey);
}
