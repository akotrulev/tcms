using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in ClientContact.Behaviour.cs.
namespace Tcms.Crm.Persistence;

/// <summary>
/// Contact information, not an identity (scope D1). NO credential, NO invitation, NO app_user link -- and adding one reopens D1 rather than extending it. CASCADE from client: these rows describe who to talk to at an organisation, and an organisation this company no longer records has nobody to talk to.
/// </summary>
public sealed partial class ClientContact : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private ClientContact()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ClientId { get; private set; }

    public string Name { get; private set; }

    public string? Role { get; private set; }

    public string? Email { get; private set; }

    public string? Phone { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public long LockVersion { get; private set; }
}
