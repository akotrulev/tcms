namespace Tcms.Repository.Cases;

/// <summary>
/// What a case query needs that the request could not carry: the gated projects, a named suite's resolved membership, the live
/// suites, and the classification filters already expanded to their descendants — the Java <c>CaseScope</c>.
/// </summary>
/// <remarks>
/// The project ids are the ones the gate handed back, never ones the request supplied, and never empty: an empty
/// <c>IN ()</c> is a syntax error, and the repair of dropping the predicate turns "this caller may see nothing" into "this
/// caller may see everything". The caller answers the empty page before building a scope. <see cref="BoundByTree"/> is false
/// only for the cross-project search, where there is no tree: "no suite predicate" is not "unfiled only", though an empty
/// <see cref="LiveSuiteIds"/> with <see cref="IncludeUnfiled"/> reads as that.
/// </remarks>
internal sealed record CaseScope
{
    public CaseScope(
        IReadOnlyCollection<Guid> projectIds,
        IReadOnlyCollection<Guid>? memberCaseIds,
        IReadOnlyCollection<Guid> liveSuiteIds,
        bool includeUnfiled,
        bool boundByTree,
        IReadOnlyCollection<Guid>? featureIds,
        IReadOnlyCollection<Guid>? testTypeIds,
        IReadOnlyCollection<Guid>? testLevelIds)
    {
        ArgumentNullException.ThrowIfNull(projectIds);
        ArgumentNullException.ThrowIfNull(liveSuiteIds);
        if (projectIds.Count == 0)
        {
            throw new ArgumentException("A case scope with no projects would be an IN (): answer the empty page above.", nameof(projectIds));
        }

        if (!boundByTree && (memberCaseIds is not null || liveSuiteIds.Count > 0))
        {
            throw new ArgumentException("A scope that is not bound by the tree cannot also name suites.", nameof(boundByTree));
        }

        ProjectIds = [.. projectIds];
        MemberCaseIds = memberCaseIds is null ? null : [.. memberCaseIds];
        LiveSuiteIds = [.. liveSuiteIds];
        IncludeUnfiled = includeUnfiled;
        BoundByTree = boundByTree;
        FeatureIds = featureIds is null ? null : [.. featureIds];
        TestTypeIds = testTypeIds is null ? null : [.. testTypeIds];
        TestLevelIds = testLevelIds is null ? null : [.. testLevelIds];
    }

    public IReadOnlyList<Guid> ProjectIds { get; }

    public IReadOnlyList<Guid>? MemberCaseIds { get; }

    public IReadOnlyList<Guid> LiveSuiteIds { get; }

    public bool IncludeUnfiled { get; }

    public bool BoundByTree { get; }

    /// <summary>The Feature filter's value and descendants; null when unfiltered, empty when the id named nothing live: no predicate versus a predicate that matches nothing.</summary>
    public IReadOnlyList<Guid>? FeatureIds { get; }

    public IReadOnlyList<Guid>? TestTypeIds { get; }

    public IReadOnlyList<Guid>? TestLevelIds { get; }

    /// <summary>The whole visible set with no suite bound of any kind: the cross-project search's scope.</summary>
    public static CaseScope AcrossProjects(IReadOnlyCollection<Guid> projectIds) =>
        new(projectIds, null, [], true, false, null, null, null);
}
