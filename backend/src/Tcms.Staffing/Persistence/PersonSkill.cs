using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in PersonSkill.Behaviour.cs.
namespace Tcms.Staffing.Persistence;

/// <summary>
/// Which people know which skills. A JOIN TABLE THAT CARRIES company_id — the shape V1 got wrong five times, because both parents are isolated so the rows look right in any one-company test.
/// </summary>
public sealed partial class PersonSkill : ICompanyOwned
{
    private PersonSkill()
    {
    }

    public Guid CompanyId { get; private set; }

    public Guid UserId { get; private set; }

    public Guid SkillId { get; private set; }

    public DateTime CreatedAt { get; private set; }
}
