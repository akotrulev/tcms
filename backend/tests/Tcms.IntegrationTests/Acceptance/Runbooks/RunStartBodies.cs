using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Runbooks;

/// <summary>
/// <c>RunStart</c>, <c>RunResultInput</c> and <c>RunbookTestInput</c> member by member, with the literals of TD2's cases: a member a test does
/// not name is left off the wire.
/// </summary>
public static class RunStartBodies
{
    public const string Build = "2.4.0+318";

    public const string Environment = "staging";

    public const string Assistant = "Claude Code";

    /// <summary>Two check lines of TD2's table W-CL (<c>docs/test-cases/045-runbooks-and-runs.md</c>) with the literal ids computed there.</summary>
    public const string SecondApproverId = "fd8f3dcd8c2aaf51";

    public const string SecondApprover = "A refund above 500.00 EUR needs a second approver.";

    public const string LateRefusalId = "747a16eb455f62c6";

    public const string LateRefusal = "A refund is refused 31 days after payment.";

    public const string Sheet = "## Check\n- " + SecondApprover + "\n- " + LateRefusal;

    /// <summary>A run of <paramref name="part"/>; a null <paramref name="areaId"/> is "No area" and is left off.</summary>
    public static CaseBody Start(Guid? areaId, int part)
    {
        var body = new CaseBody().With("part", part).With("build", Build).With("environment", Environment).With("assistant", Assistant);
        return areaId is null ? body : body.With("areaId", areaId);
    }

    public static CaseBody Passed(string observed, string surface = "SCREEN") => Result("PASSED", surface, observed);

    public static CaseBody Failed(string observed, string surface = "SCREEN") => Result("FAILED", surface, observed);

    public static CaseBody NotRun(string why) => Result("NOT_RUN", null, why);

    public static CaseBody Result(string outcome, string? surface, string? observed)
    {
        var body = new CaseBody().With("outcome", outcome);
        if (surface is not null)
        {
            body.With("checked", surface);
        }

        return observed is null ? body : body.With("observed", observed);
    }

    public static CaseBody Test(string title, string body) => new CaseBody().With("title", title).With("body", body);

    public static CaseBody Carry(string issueKey, string checkId, string checkText) =>
        new CaseBody().With("issueKey", issueKey).With("checkId", checkId).With("checkText", checkText);

    /// <summary>The issue carried as a whole.</summary>
    public static CaseBody CarryIssue(string issueKey) => new CaseBody().With("issueKey", issueKey);
}
