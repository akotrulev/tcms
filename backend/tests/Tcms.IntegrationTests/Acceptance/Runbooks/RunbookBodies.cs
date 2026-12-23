using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Runbooks;

/// <summary>
/// <c>RunbookNotesInput</c>, <c>RunbookTestInput</c> and <c>CarriedCheckInput</c> member by member: a member a test does not name is left
/// off the wire.
/// </summary>
public static class RunbookBodies
{
    /// <summary>The first notes of a runbook: no <c>replaces</c>.</summary>
    public static CaseBody Notes(string body) => new CaseBody().With("body", body);

    /// <summary>Notes saved over the revision <paramref name="replaces"/> the caller read.</summary>
    public static CaseBody Notes(string body, Guid? replaces) => Notes(body).With("replaces", replaces);

    /// <summary>A test with the two required members; an update adds <c>replaces</c> and whatever else the whole test holds.</summary>
    public static CaseBody Test(string title, string body) => new CaseBody().With("title", title).With("body", body);

    public static CaseBody Carry(string issueKey, RunbookCheck check)
    {
        ArgumentNullException.ThrowIfNull(check);
        return new CaseBody().With("issueKey", issueKey).With("checkId", check.Id).With("checkText", check.Text);
    }

    /// <summary>The issue carried as a whole: neither a check's id nor its text.</summary>
    public static CaseBody CarryIssue(string issueKey) => new CaseBody().With("issueKey", issueKey);

    /// <summary>A test's earlier text, as its history reads it, saved again over <paramref name="replaces"/>.</summary>
    public static CaseBody Restoring(RunbookRevision earlier, Guid replaces)
    {
        ArgumentNullException.ThrowIfNull(earlier);
        var title = earlier.Title ?? throw new ArgumentException("The notes' revision has no title.", nameof(earlier));
        return Test(title, earlier.Body)
            .With(
                "carries",
                earlier.Carries.Select(carry => new CaseBody()
                    .With("issueKey", carry.IssueKey)
                    .With("checkId", carry.CheckId)
                    .With("checkText", carry.CheckText)))
            .With("replaces", replaces);
    }

    /// <summary>
    /// TP-007's whole test: two carries, a test case, a stack and "every run", saved over <paramref name="replaces"/> and retired or not.
    /// </summary>
    public static CaseBody LateRefund(string issueKey, string wholeIssueKey, Guid stackId, Guid replaces, bool retired) =>
        Test("Late refund", "Refund a payment on day 31.")
            .With("carries", new[] { Carry(issueKey, RunbookCheck.SecondApprover), CarryIssue(wholeIssueKey) })
            .With("caseKeys", new[] { "STK-TC-1" })
            .With("stackId", stackId)
            .With("everyRun", true)
            .With("retired", retired)
            .With("replaces", replaces);
}
