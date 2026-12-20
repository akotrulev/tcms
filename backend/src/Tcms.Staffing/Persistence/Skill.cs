using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in Skill.Behaviour.cs.
namespace Tcms.Staffing.Persistence;

/// <summary>
/// A company&apos;s skill vocabulary. CITEXT so &quot;Playwright&quot; and &quot;playwright&quot; are one skill — a directory whose filter misses half the people who have the skill is worse than no filter.
/// </summary>
public sealed partial class Skill : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private Skill()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    /// <summary>
    /// CITEXT. The entity mapping it MUST declare @Column(columnDefinition = &quot;citext&quot;) or the context refuses to start under ddl-auto: validate — AppUser.email&apos;s trap, same reason.
    /// </summary>
    public string Name { get; private set; }

    public DateTime CreatedAt { get; private set; }
}
