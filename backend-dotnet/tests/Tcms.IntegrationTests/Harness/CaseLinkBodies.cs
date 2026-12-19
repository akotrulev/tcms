namespace Tcms.IntegrationTests.Harness;

/// <summary>The external-link and issue-link request bodies, member by member (plan 029 Q2): a null argument is a member left out.</summary>
public static class CaseLinkBodies
{
    public static CaseBody Git(string? repo, string? path, int? lineStart, int? lineEnd, string? commitSha)
    {
        var body = new CaseBody().With("targetKind", "EXTERNAL_GIT");
        foreach (var (name, value) in new (string, object?)[]
                 {
                     ("repo", repo), ("path", path), ("lineStart", lineStart), ("lineEnd", lineEnd), ("commitSha", commitSha),
                 })
        {
            if (value is not null)
            {
                body.With(name, value);
            }
        }

        return body;
    }

    /// <summary>Lines 40 to 58 of the refund class, pinned to a commit.</summary>
    public static CaseBody RefundLines() => Git("acme/checkout-service", "src/Refund.java", 40, 58, "4f9c2b1");

    public static CaseBody Url(string url, string? relationship = null)
    {
        var body = new CaseBody().With("targetKind", "EXTERNAL_URL").With("url", url);
        return relationship is null ? body : body.With("relationship", relationship);
    }

    public static CaseBody Issue(Guid bindingId, string issueId, string url) =>
        new CaseBody().With("bindingId", bindingId).With("issueId", issueId).With("url", url);
}
