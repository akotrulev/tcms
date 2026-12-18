namespace Tcms.IntegrationTests.Harness;

/// <summary>The request bodies of the run operations, member by member, as the Java tests built their maps (plan 028 Q2).</summary>
public static class RunBodies
{
    /// <summary>The create the SPA sends for a plan: every optional scalar <c>null</c> and no case named.</summary>
    public static CaseBody FromPlan(string name, Guid? planId) =>
        new CaseBody()
            .With("name", name)
            .With("planId", planId)
            .With("configurationId", null)
            .With("releaseVersion", null)
            .With("buildNumber", null)
            .With("caseIds", Array.Empty<Guid>())
            .With("assigneeId", null);

    /// <summary>The ad hoc run: no plan, scoped by the cases named.</summary>
    public static CaseBody OnCases(string name, params Guid[] caseIds) => OnScope(name, caseIds, [], []);

    /// <summary>No plan, and the three scope arms: cases, suites and tags.</summary>
    public static CaseBody OnScope(string name, IReadOnlyList<Guid> caseIds, IReadOnlyList<Guid> suiteIds, IReadOnlyList<string> tags) =>
        FromPlan(name, null)
            .With("caseIds", caseIds)
            .With("suiteIds", suiteIds)
            .With("tags", tags);

    /// <summary>A clone's whole required body: the new name.</summary>
    public static CaseBody Named(string name) => new CaseBody().With("name", name);

    /// <summary>A run status move.</summary>
    public static CaseBody Status(string status) => new CaseBody().With("status", status);

    /// <summary>The single row's assignee; <c>null</c> takes the row off everybody.</summary>
    public static CaseBody Assignee(Guid? assigneeId) => new CaseBody().With("assigneeId", assigneeId);

    /// <summary><c>ASSIGN</c>: every named row to one person, or to nobody.</summary>
    public static CaseBody Assign(IReadOnlyList<Guid> executionIds, Guid? assigneeId, bool dryRun) =>
        new CaseBody()
            .With("action", "ASSIGN")
            .With("executionIds", executionIds)
            .With("dryRun", dryRun)
            .With("payload", Assignee(assigneeId));

    /// <summary><c>DISTRIBUTE</c>: the named rows split across the people, in the order they are listed.</summary>
    public static CaseBody Distribute(IReadOnlyList<Guid> executionIds, IReadOnlyList<Guid> assigneeIds, bool dryRun) =>
        new CaseBody()
            .With("action", "DISTRIBUTE")
            .With("executionIds", executionIds)
            .With("dryRun", dryRun)
            .With("payload", new CaseBody().With("assigneeIds", assigneeIds));
}
