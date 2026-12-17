using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in CaseAutomationTag.Behaviour.cs.
namespace Tcms.Repository.Persistence;

public sealed partial class CaseAutomationTag : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private CaseAutomationTag()
    {
    }
#pragma warning restore CS8618

    public Guid CompanyId { get; private set; }

    public Guid CaseId { get; private set; }

    public string Tag { get; private set; }
}
