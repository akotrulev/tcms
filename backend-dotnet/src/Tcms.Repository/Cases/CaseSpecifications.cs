using Microsoft.EntityFrameworkCore;
using Tcms.Repository.Persistence;
using Tcms.Tenancy.Persistence;

namespace Tcms.Repository.Cases;

/// <summary>
/// One <see cref="CaseQuery"/> and <see cref="CaseScope"/> → one composed <c>IQueryable&lt;TestCase&gt;</c>, built once and
/// reused by the page, the count and every facet — the Java <c>CaseSpecifications</c> (plan 027 D3). A total that disagrees with
/// the page makes a last page that renders empty, and a facet that disagrees with the grid makes a chip promise 12 rows and
/// deliver 9; so the predicate is written once and the queries differ only in what they select.
/// </summary>
/// <remarks>
/// <para>
/// Nothing here asks whether the caller may see anything: the company is the named filter plus RLS, the project the gate that
/// handed the ids over. What is here is scoping the caller already passed. On the cross-project search the project predicate
/// is the whole project boundary and RLS is not behind it, since every project of the company is RLS-visible to the session.
/// </para>
/// <para>
/// <c>q</c> is a <c>LIKE</c> with <c>\</c> as the escape character over the lower-cased title and description, never the
/// <c>search_vector</c>: full-text matches lexemes, so the prefix <c>refun</c> would not find "refunds" in a type-ahead.
/// </para>
/// </remarks>
internal static class CaseSpecifications
{
    private const string Escape = "\\";

    public static IQueryable<TestCase> Matching(this TcmsDbContext db, CaseQuery request, CaseScope scope)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(scope);

        var projectIds = scope.ProjectIds.ToArray();
        var cases = db.Set<TestCase>().AsNoTracking().Where(row => projectIds.Contains(row.ProjectId) && row.DeletedAt == null);
        cases = InSuiteScope(cases, scope);
        cases = ByIds(cases, request);
        cases = Tagged(db, cases, request);
        cases = KeyOrText(cases, request);
        cases = Classified(db, cases, scope.FeatureIds);
        cases = Classified(db, cases, scope.TestTypeIds);
        cases = Classified(db, cases, scope.TestLevelIds);
        cases = OwnedBy(cases, request);
        cases = InStatuses(cases, request);
        cases = Healthy(db, cases, request);
        return ExecutedInRelease(cases, request);
    }

    public static string WireName<TEnum>(TEnum value)
        where TEnum : struct, Enum => value.ToString();

    /// <summary>
    /// The suite bound, or none. None is not any combination of the scope's fields: an empty live-suite list with unfiled included
    /// is the "unfiled only" filter, which is why <see cref="CaseScope.BoundByTree"/> is a field. A case in a soft-deleted suite
    /// is out of the project's own grid (its folder is gone from the tree) and still findable by search.
    /// </summary>
    private static IQueryable<TestCase> InSuiteScope(IQueryable<TestCase> cases, CaseScope scope)
    {
        if (!scope.BoundByTree)
        {
            return cases;
        }

        if (scope.MemberCaseIds is { } members)
        {
            var memberIds = members.ToArray();
            return cases.Where(row => memberIds.Contains(row.Id));
        }

        Guid?[] live = [.. scope.LiveSuiteIds.Select(id => (Guid?)id)];
        if (!scope.IncludeUnfiled)
        {
            return cases.Where(row => live.Contains(row.SuiteId));
        }

        return live.Length == 0
            ? cases.Where(row => row.SuiteId == null)
            : cases.Where(row => live.Contains(row.SuiteId) || row.SuiteId == null);
    }

    private static IQueryable<TestCase> ByIds(IQueryable<TestCase> cases, CaseQuery request)
    {
        if (request.Ids.Count == 0)
        {
            return cases;
        }

        var ids = request.Ids.ToArray();
        return cases.Where(row => ids.Contains(row.Id));
    }

    /// <summary>Every tag named, AND rather than OR (the opposite of a suite's tag rules, which union): a second chip narrows. Matched exactly.</summary>
    private static IQueryable<TestCase> Tagged(TcmsDbContext db, IQueryable<TestCase> cases, CaseQuery request)
    {
        foreach (var tag in request.Tags)
        {
            var carrying = db.Set<CaseTag>().Where(row => row.Tag == tag).Select(row => row.CaseId);
            cases = cases.Where(row => carrying.Contains(row.Id));
        }

        return cases;
    }

    private static IQueryable<TestCase> KeyOrText(IQueryable<TestCase> cases, CaseQuery request)
    {
        if (request.KeySeq is { } keySeq)
        {
            return cases.Where(row => row.KeySeq == keySeq);
        }

        if (!request.HasFreeText || request.Q is not { } text)
        {
            return cases;
        }

        var needle = "%" + EscapeLike(text.ToLowerInvariant()) + "%";
        return cases.Where(row =>
            EF.Functions.Like(row.Title.ToLower(), needle, Escape)
            || EF.Functions.Like((row.Description ?? string.Empty).ToLower(), needle, Escape));
    }

    /// <summary>
    /// A membership test, never a join: a case carries one row per classification, so a join would list a case three times for
    /// three features. Null is unfiltered; empty is "the id named nothing live", which matches nothing.
    /// </summary>
    private static IQueryable<TestCase> Classified(TcmsDbContext db, IQueryable<TestCase> cases, IReadOnlyList<Guid>? valueIds)
    {
        if (valueIds is null)
        {
            return cases;
        }

        if (valueIds.Count == 0)
        {
            return cases.Where(_ => false);
        }

        var values = valueIds.ToArray();
        var classified = db.Set<CaseClassification>().Where(row => values.Contains(row.ValueId)).Select(row => row.CaseId);
        return cases.Where(row => classified.Contains(row.Id));
    }

    private static IQueryable<TestCase> OwnedBy(IQueryable<TestCase> cases, CaseQuery request) =>
        request.OwnerId is { } owner ? cases.Where(row => row.OwnerId == owner) : cases;

    /// <summary>Empty is "unset", never "match nothing": an omitted parameter and an empty one are the same bytes.</summary>
    private static IQueryable<TestCase> InStatuses(IQueryable<TestCase> cases, CaseQuery request)
    {
        string[] lifecycle = [.. request.LifecycleStatus.Select(WireName)];
        string[] automation = [.. request.AutomationStatus.Select(WireName)];
        string[] priority = [.. request.Priority.Select(WireName)];
        if (lifecycle.Length > 0)
        {
            cases = cases.Where(row => lifecycle.Contains(row.LifecycleStatus));
        }

        if (automation.Length > 0)
        {
            cases = cases.Where(row => automation.Contains(row.AutomationStatus));
        }

        return priority.Length > 0 ? cases.Where(row => priority.Contains(row.Priority)) : cases;
    }

    /// <summary>OR within the signals: two chips selected must never return fewer rows than one.</summary>
    private static IQueryable<TestCase> Healthy(TcmsDbContext db, IQueryable<TestCase> cases, CaseQuery request)
    {
        if (request.HealthSignal.Count == 0)
        {
            return cases;
        }

        var raised = db.Set<CaseHealth>().Where(HealthSignals.AnyOf(request.HealthSignal)).Select(row => row.CaseId);
        return cases.Where(row => raised.Contains(row.Id));
    }

    /// <summary>
    /// "Executed in this release" matches nothing: the filter is defined over executions and none are ported, so the honest answer
    /// is none. Dropping the parameter would return the whole project labelled with a release the data never named.
    /// </summary>
    private static IQueryable<TestCase> ExecutedInRelease(IQueryable<TestCase> cases, CaseQuery request) =>
        request.ReleaseVersion is null ? cases : cases.Where(_ => false);

    internal static string EscapeLike(string value) =>
        value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal);
}
