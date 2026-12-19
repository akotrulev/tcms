namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The plan request bodies, written member by member (plan 028 Q1): the plan endpoints read a list left out as "leave it
/// alone", <c>[]</c> as "clear it" and a scalar <c>null</c> as "clear it", which a typed input that always sends every
/// member cannot say.
/// </summary>
public static class PlanBodies
{
    /// <summary>The create the SPA's dialog sends: a name, every optional scalar <c>null</c> and an empty scope.</summary>
    public static CaseBody New(string name) =>
        new CaseBody()
            .With("name", name)
            .With("description", null)
            .With("milestoneName", null)
            .With("milestoneDate", null)
            .With("suiteIds", Array.Empty<Guid>())
            .With("caseIds", Array.Empty<Guid>());

    /// <summary>The smallest edit (and the clone's whole body): the name and nothing else.</summary>
    public static CaseBody Named(string name) => new CaseBody().With("name", name);

    /// <summary>One entry or exit criterion; a <c>null</c> value or label is written as JSON <c>null</c>.</summary>
    public static CaseBody Criterion(string metric, string op, double? value, string? label) =>
        new CaseBody()
            .With("metric", metric)
            .With("op", op)
            .With("value", value)
            .With("label", label);

    /// <summary>A named section with its three arms.</summary>
    public static CaseBody Section(string name, IReadOnlyList<Guid> caseIds, IReadOnlyList<Guid> suiteIds, IReadOnlyList<string> tags) =>
        new CaseBody()
            .With("name", name)
            .With("caseIds", caseIds)
            .With("suiteIds", suiteIds)
            .With("tags", tags);

    /// <summary>An archive request.</summary>
    public static CaseBody Archived(bool archived) => new CaseBody().With("archived", archived);

    /// <summary>A status request; <paramref name="status"/> is text so a value outside the vocabulary can be sent.</summary>
    public static CaseBody Status(string status) => new CaseBody().With("status", status);

    /// <summary>
    /// The edit that fills every field a plan has beyond the create dialog's: both scope arms, a tag, two sections (one
    /// empty), both prose texts and both criteria lists — what a clone has to carry across.
    /// </summary>
    public static CaseBody Full(string name, Guid suiteId, Guid caseId, Guid sectionCaseId) =>
        Named(name)
            .With("description", "Everything shipping in 4.3.")
            .With("milestoneName", "4.3")
            .With("milestoneDate", "2026-09-01")
            .With("suiteIds", new[] { suiteId })
            .With("caseIds", new[] { caseId })
            .With("tags", new[] { "regression" })
            .With("sections", new[] { Section("Payments", [sectionCaseId], [], ["smoke"]), Section("Not started", [], [], []) })
            .With("scopeText", "The refund paths.")
            .With("outOfScopeText", "Anything behind the flag.")
            .With("entryCriteria", new[] { Criterion("cases_approved", ">=", 0.9, null) })
            .With("exitCriteria", new[] { Criterion("pass_rate", ">=", 0.95, null) });
}
