// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in ApiTokenLookup.Behaviour.cs.
namespace Tcms.Identity.Persistence;

/// <summary>
/// Instance-level, NO RLS (ERD §0.1 exception list, decided here). Answers exactly one question — which company does this digest belong to — because it is asked before any company context can exist. Holds no name, owner, role or project: everything else is read from the RLS-protected api_token row once the context is open.
/// </summary>
public sealed partial class ApiTokenLookup
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private ApiTokenLookup()
    {
    }
#pragma warning restore CS8618

    public string TokenHash { get; private set; }

    /// <summary>
    /// The policed row carrying the lifecycle. expires_at and revoked_at are deliberately NOT duplicated here: revocation is enforced inside the isolation boundary, on the row an operator can see.
    /// </summary>
    public Guid TokenId { get; private set; }

    public Guid CompanyId { get; private set; }
}
