namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// <c>IssueInput</c> and <c>IssueUpdate</c> member by member (plan 030 Q1): an absent member leaves a field alone and an explicit
/// <c>null</c> clears it, which a typed input that always sends every member cannot say.
/// </summary>
public static class IssueBodies
{
    /// <summary>The three members a create requires; <c>With</c> adds the rest.</summary>
    public static CaseBody New(Guid projectId, Guid typeId, string title) =>
        new CaseBody().With("projectId", projectId).With("typeId", typeId).With("title", title);
}
