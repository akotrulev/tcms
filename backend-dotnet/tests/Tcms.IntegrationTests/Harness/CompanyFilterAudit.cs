using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Tcms.Tenancy.Persistence;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Compares the host's EF model with the tables Postgres actually protects, both ways, as
/// <c>Entity (table)</c> strings. The protected set comes from <c>pg_class</c>, never from a list here.
/// </summary>
public static class CompanyFilterAudit
{
    /// <summary>Entities mapped to an RLS table that do not declare the company filter.</summary>
    public static IReadOnlyList<string> UnfilteredOnRlsTables(IModel model, IReadOnlyCollection<string> rlsTables) =>
        Describe(model, entity => rlsTables.Contains(entity.GetTableName()) && !HasCompanyFilter(entity));

    /// <summary>Entities mapped to an instance-level table that declare the company filter anyway.</summary>
    public static IReadOnlyList<string> FilteredOnInstanceTables(IModel model, IReadOnlyCollection<string> rlsTables) =>
        Describe(model, entity => !rlsTables.Contains(entity.GetTableName()) && HasCompanyFilter(entity));

    /// <summary>Entities mapped to an RLS table at all — the precondition that keeps the first check from being vacuous.</summary>
    public static IReadOnlyList<string> OnRlsTables(IModel model, IReadOnlyCollection<string> rlsTables) =>
        Describe(model, entity => rlsTables.Contains(entity.GetTableName()));

    private static bool HasCompanyFilter(IEntityType entity) =>
        entity.GetDeclaredQueryFilters().Any(filter => filter.Key == TcmsDbContext.CompanyFilterName);

    private static List<string> Describe(IModel model, Func<IEntityType, bool> selected)
    {
        ArgumentNullException.ThrowIfNull(model);
        return model.GetEntityTypes()
            .Where(selected)
            .Select(entity => $"{entity.ClrType.Name} ({entity.GetTableName()})")
            .Order(StringComparer.Ordinal)
            .ToList();
    }
}
