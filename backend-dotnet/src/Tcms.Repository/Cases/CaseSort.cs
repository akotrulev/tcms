using Suite = Tcms.Repository.Persistence.Suite;
using TestCase = Tcms.Repository.Persistence.TestCase;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Repository.Persistence;
using Tcms.Tenancy.Persistence;

namespace Tcms.Repository.Cases;

/// <summary>
/// The case list's order — the Java <c>CaseSort</c>: <c>field,dir</c> over an allow-list. An unknown field is the default order
/// rather than a 400, since the SPA keeps a stale column in a bookmarked URL, and that is a harmless failure where a 400 is a
/// dead page. Every order ends in <c>key_seq</c> and then the id, never the text key (<c>TC-10</c> sorts before <c>TC-9</c> as
/// text): paging over a sort with ties repeats and drops rows.
/// </summary>
internal static class CaseSort
{
    public const string Default = "keySeq,asc";

    public static IOrderedQueryable<TestCase> OrderedBy(this IQueryable<TestCase> cases, TcmsDbContext db, string? sort)
    {
        ArgumentNullException.ThrowIfNull(cases);
        ArgumentNullException.ThrowIfNull(db);
        var parts = (string.IsNullOrWhiteSpace(sort) ? Default : sort).Split(',', 2);
        var descending = parts.Length > 1 && string.Equals(parts[1].Trim(), "desc", StringComparison.OrdinalIgnoreCase);

        var ordered = parts[0].Trim().ToLowerInvariant() switch
        {
            "title" => First(cases, row => row.Title, descending),
            "updatedat" => First(cases, row => row.UpdatedAt, descending),
            "lifecyclestatus" => First(cases, Ranked(row => row.LifecycleStatus, Enum.GetValues<LifecycleStatus>()), descending),
            "priority" => First(cases, Ranked(row => row.Priority, Enum.GetValues<Priority>()), descending),
            "automationstatus" => First(cases, Ranked(row => row.AutomationStatus, Enum.GetValues<AutomationStatus>()), descending),
            "suitename" => First(
                cases,
                row => db.Set<Suite>().Where(suite => suite.Id == row.SuiteId).Select(suite => suite.Name).FirstOrDefault(),
                descending),
            _ => null,
        };

        return (ordered ?? cases.OrderBy(row => row.KeySeq)).ThenBy(row => row.KeySeq).ThenBy(row => row.Id);
    }

    private static IOrderedQueryable<TestCase> First<TKey>(IQueryable<TestCase> cases, Expression<Func<TestCase, TKey>> key, bool descending) =>
        descending ? cases.OrderByDescending(key) : cases.OrderBy(key);

    /// <summary>The enum's declared order as a CASE, so "priority" sorts CRITICAL first rather than alphabetically; a value outside the list sorts last.</summary>
    private static Expression<Func<TestCase, int>> Ranked<TEnum>(Expression<Func<TestCase, string>> column, TEnum[] declared)
        where TEnum : struct, Enum
    {
        Expression rank = Expression.Constant(declared.Length);
        for (var position = declared.Length - 1; position >= 0; position--)
        {
            rank = Expression.Condition(
                Expression.Equal(column.Body, Expression.Constant(declared[position].ToString())),
                Expression.Constant(position),
                rank);
        }

        return Expression.Lambda<Func<TestCase, int>>(rank, column.Parameters);
    }
}
