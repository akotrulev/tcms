using System.Linq.Expressions;
using System.Reflection;
using Microsoft.EntityFrameworkCore;

namespace Tcms.Tenancy.Persistence;

/// <summary>
/// The one context every module shares (plan 025 D6): a module's write and its outbox row commit in one
/// transaction. Each registered module contributes its assembly's configurations; module code reads and
/// writes through <c>Set&lt;T&gt;()</c>.
/// </summary>
/// <remarks>
/// Every <see cref="ICompanyOwned"/> entity gets the <see cref="CompanyFilterName"/> query filter —
/// <c>company_id</c> equals the scope's company — the application layer above RLS that the Java
/// <c>CompanyFilter</c> was. In the instance scope the filter compares with null and matches nothing,
/// as the policy does. Never <c>Database.Migrate()</c> or <c>EnsureCreated()</c>: <see cref="TcmsMigrator"/> owns the schema.
/// </remarks>
public sealed class TcmsDbContext(
    DbContextOptions<TcmsDbContext> options,
    ICompanyContext companyContext,
    IEnumerable<TcmsModelModule> modules) : DbContext(options)
{
    /// <summary>The query filter's name, for the rare instance-level read that must pass <c>IgnoreQueryFilters([…])</c>.</summary>
    public const string CompanyFilterName = "company";

    private readonly IReadOnlyList<Assembly> moduleAssemblies = modules
        .Select(module => module.Assembly)
        .Distinct()
        .OrderBy(assembly => assembly.FullName, StringComparer.Ordinal)
        .ToList();

    /// <summary>What the model was built from, so the model cache keeps one model per module set.</summary>
    internal string ModelKey => string.Join('|', moduleAssemblies.Select(assembly => assembly.FullName));

    /// <summary>Read by the query filter on every query, so each scope filters by its own company.</summary>
    private Guid? CurrentCompanyId => companyContext.CompanyId;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasPostgresExtension("ltree").HasPostgresExtension("pg_trgm").HasPostgresExtension("citext");
        foreach (var assembly in moduleAssemblies)
        {
            modelBuilder.ApplyConfigurationsFromAssembly(assembly);
        }

        foreach (var entityType in modelBuilder.Model.GetEntityTypes()
                     .Where(type => typeof(ICompanyOwned).IsAssignableFrom(type.ClrType))
                     .ToList())
        {
            modelBuilder.Entity(entityType.ClrType).HasQueryFilter(CompanyFilterName, CompanyFilter(entityType.ClrType));
        }
    }

    private LambdaExpression CompanyFilter(Type entityClrType)
    {
        var entity = Expression.Parameter(entityClrType, "entity");
        var companyId = Expression.Property(entity, nameof(ICompanyOwned.CompanyId));
        var current = Expression.Property(Expression.Constant(this), nameof(CurrentCompanyId));
        return Expression.Lambda(Expression.Equal(Expression.Convert(companyId, typeof(Guid?)), current), entity);
    }
}
