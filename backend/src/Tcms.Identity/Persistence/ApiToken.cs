using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in ApiToken.Behaviour.cs.
namespace Tcms.Identity.Persistence;

public sealed partial class ApiToken : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private ApiToken()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    /// <summary>
    /// Bound at issue time. The request path must match this company or the call is rejected.
    /// </summary>
    public Guid CompanyId { get; private set; }

    public string Name { get; private set; }

    public Guid OwnerId { get; private set; }

    /// <summary>
    /// A token carries a ROLE, never the full rights of the issuing user (plan §6b). A CI token holds Automation Service and nothing more: project:read, case:create restricted to the quarantine folder, result:submit and issue:write. A leaked one can post results, add quarantine stubs and write issues, and cannot edit or delete a real case, close a run or cut a release, or reach another company.
    /// </summary>
    public Guid RoleId { get; private set; }

    public Guid? ProjectId { get; private set; }

    public DateTime? ExpiresAt { get; private set; }

    public DateTime? LastUsedAt { get; private set; }

    public DateTime? RevokedAt { get; private set; }

    public DateTime CreatedAt { get; private set; }

    /// <summary>
    /// The leading characters of the secret, for recognition in a list. NOT a credential: it is a deliberate partial disclosure of a 256-bit secret, and the digest lives in api_token_lookup.
    /// </summary>
    public string TokenPrefix { get; private set; }

    /// <summary>
    /// API is what a person mints and sees. IN_APP_ASSISTANT and SERVER_AGENT rows have NO api_token_lookup row, so no secret opens them: the API signs a short credential for the first and the gateway holds the server agent&apos;s. Both are left out of every token list and cannot be revoked from one.
    /// </summary>
    public string Purpose { get; private set; }
}
