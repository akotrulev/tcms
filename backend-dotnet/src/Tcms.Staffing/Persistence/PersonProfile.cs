using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in PersonProfile.Behaviour.cs.
namespace Tcms.Staffing.Persistence;

/// <summary>
/// Contracted hours and the three facts directory.html shows about a person. Company-owned because one account may belong to several companies (identity package comment) and be contracted differently in each — 40h at one client, 20h at another.
/// </summary>
public sealed partial class PersonProfile : ICompanyOwned
{
    private PersonProfile()
    {
    }

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid UserId { get; private set; }

    public decimal WeeklyHours { get; private set; }

    public string? JobTitle { get; private set; }

    public string? Location { get; private set; }

    /// <summary>
    /// 017 D-b — a DATE, so directory.html&apos;s &quot;6 years&quot; is derived and cannot rot. A stored integer is correct on the day it is typed and wrong every day after, with nothing to notice.
    /// </summary>
    public DateOnly? ExperienceSince { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public long LockVersion { get; private set; }
}
