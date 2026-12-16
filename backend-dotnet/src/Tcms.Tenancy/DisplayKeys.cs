using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;

namespace Tcms.Tenancy;

/// <summary>
/// Reserves display-key numbers from the company's <c>key_sequence</c> row — the Java <c>DisplayKeys</c>. One
/// <c>UPDATE … RETURNING</c> takes the row lock, so two callers never get one number; the lock is held by the
/// caller's transaction until the rows using the numbers commit, and a rollback gives the numbers back.
/// </summary>
/// <remarks>
/// Not <c>MAX(key_seq) + 1</c>: that issues one number twice under concurrency and reissues a deleted key. Each
/// company counts from one per entity type, because a shared counter leaks how many cases another client wrote.
/// </remarks>
public sealed class DisplayKeys(TcmsDbContext db, ICompanyContext companyContext) : IDisplayKeys
{
    public async Task<DisplayKeyAllocation> AllocateAsync(DisplayKeyEntityType type, int count, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        var companyId = companyContext.CompanyId ?? throw new CompanyContextMissingException();
        var entityType = SequenceName(type);
        var rows = await db.Database.SqlQuery<ReservedBlock>(
                $"""
                 UPDATE key_sequence SET next_value = next_value + {count}
                  WHERE company_id = {companyId} AND entity_type = {entityType}
                 RETURNING prefix AS "Prefix", next_value - {count} AS "FirstValue"
                 """)
            .ToListAsync(cancellationToken);
        if (rows.Count == 0)
        {
            throw new InvalidOperationException(
                $"Company {companyId} has no {entityType} key counter. Re-run provision-company for it — the command is idempotent and seeds the five key_sequence rows (migration V5).");
        }

        return new DisplayKeyAllocation(rows[0].Prefix, rows[0].FirstValue, count);
    }

    /// <summary>The <c>key_sequence.entity_type</c> value — the Java enum constant's name.</summary>
    internal static string SequenceName(DisplayKeyEntityType type) =>
        type switch
        {
            DisplayKeyEntityType.Case => "CASE",
            DisplayKeyEntityType.Suite => "SUITE",
            DisplayKeyEntityType.Plan => "PLAN",
            DisplayKeyEntityType.Run => "RUN",
            DisplayKeyEntityType.DocPage => "DOC_PAGE",
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Not a display-key entity type."),
        };

    private sealed record ReservedBlock(string Prefix, long FirstValue);
}
