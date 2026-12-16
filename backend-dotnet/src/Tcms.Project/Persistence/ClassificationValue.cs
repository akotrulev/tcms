using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in ClassificationValue.Behaviour.cs.
namespace Tcms.Project.Persistence;

public sealed partial class ClassificationValue : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private ClassificationValue()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid DimensionId { get; private set; }

    public Guid? ParentId { get; private set; }

    /// <summary>
    /// Materialized path. Selecting a feature must include descendants by default (plan §6q).
    /// </summary>
    public LTree Path { get; private set; }

    public string Name { get; private set; }

    public string? Color { get; private set; }

    public int Position { get; private set; }

    public DateTime? DeletedAt { get; private set; }
}
