using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in CompanyEmailDomain.Behaviour.cs.
namespace Tcms.Identity.Persistence;

/// <summary>
/// Which companies claim an email domain, for provider discovery (§6r). Deliberately NOT unique instance-wide -- several companies may claim one domain. Discovery must answer IDENTICALLY whether the domain maps to one company, several, or none, or login becomes an oracle for which companies exist on the instance.
/// </summary>
public sealed partial class CompanyEmailDomain : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private CompanyEmailDomain()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public string Domain { get; private set; }

    public DateTime CreatedAt { get; private set; }
}
