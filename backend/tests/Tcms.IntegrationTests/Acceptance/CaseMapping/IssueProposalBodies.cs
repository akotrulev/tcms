using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.CaseMapping;

/// <summary>
/// The bodies of a proposal for an issue. The case is a legal one that names no suite and no classification, so the area it
/// ends in can only come from the issue.
/// </summary>
public static class IssueProposalBodies
{
    public const string FiledAction = "Open Refunds";

    /// <summary><c>POST …/ai-proposals</c>; a null <paramref name="issueKey"/> or <paramref name="reason"/> is left off.</summary>
    public static string Filing(string title, string? issueKey, string? reason)
    {
        var body = new CaseBody().With("testCase", Case(title, FiledAction));
        var named = issueKey is null ? body : body.With("issueKey", issueKey);
        return (reason is null ? named : named.With("reason", reason)).ToJson();
    }

    /// <summary><c>POST …/accept</c> with the case a person edited.</summary>
    public static CaseBody Edited(string title, string action) => new CaseBody().With("testCase", Case(title, action));

    private static CaseBody Case(string title, string action) =>
        new CaseBody()
            .With("title", title)
            .With("stepFormat", "STRUCTURED")
            .With("priority", "MEDIUM")
            .With("automationStatus", "MANUAL")
            .With("steps", new[] { new CaseBody().With("action", action).With("expectedResult", "The refunds are listed") });
}
