namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The artifact request bodies, member by member (plan 029 Q2), as the Java tests wrote them: a member left out is absent, and a
/// <c>null</c> job or description is an explicit <c>null</c>.
/// </summary>
public static class ArtifactBodies
{
    public static CaseBody ProjectLink(string category, string title, string url) =>
        Link(new CaseBody().With("scope", "PROJECT"), category, title, url);

    public static CaseBody PlanLink(Guid planId, string category, string title, string url) =>
        Link(new CaseBody().With("scope", "PLAN").With("planId", planId), category, title, url);

    /// <summary>The ordinary PROJECT-scope registration: a Compliance link whose address is made of its title.</summary>
    public static CaseBody Url(string title) =>
        ProjectLink("Compliance", title, $"https://docs.example.test/{title.ToLowerInvariant().Replace(' ', '-')}");

    /// <summary>The ordinary PLAN-scope registration.</summary>
    public static CaseBody Cycle(Guid planId, string title) => PlanLink(planId, "Cycle", title, "https://docs.example.test/plan-doc");

    /// <summary><see cref="Url"/> registered as a sign-off record.</summary>
    public static CaseBody SignOff(string title) => Url(title).With("writeOnce", true);

    public static CaseBody DocPageRef(string title, Guid pageId) =>
        new CaseBody().With("scope", "PROJECT").With("category", "Strategy").With("kind", "DOC_PAGE_REF").With("title", title).With("docPageId", pageId);

    /// <summary>A pinned report names a job and carries no payload of its own; a null job is sent as JSON <c>null</c>.</summary>
    public static CaseBody PinnedReport(string title, Guid? reportJobId) =>
        new CaseBody()
            .With("scope", "PROJECT")
            .With("category", "Compliance")
            .With("kind", "GENERATED_REPORT")
            .With("title", title)
            .With("reportJobId", reportJobId);

    /// <summary>The three editable fields.</summary>
    public static CaseBody Edit(string title, string category, string? description) =>
        new CaseBody().With("title", title).With("category", category).With("description", description);

    /// <summary>The <c>artifact</c> part of a PROJECT-scope upload: no kind, the endpoint only registers files.</summary>
    public static CaseBody ProjectUpload(string category, string title) =>
        new CaseBody().With("scope", "PROJECT").With("category", category).With("title", title);

    public static CaseBody PlanUpload(Guid planId, string category, string title) =>
        new CaseBody().With("scope", "PLAN").With("planId", planId).With("category", category).With("title", title);

    private static CaseBody Link(CaseBody scoped, string category, string title, string url) =>
        scoped.With("category", category).With("kind", "EXTERNAL_URL").With("title", title).With("url", url);
}
