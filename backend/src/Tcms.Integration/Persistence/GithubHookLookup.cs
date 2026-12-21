// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in GithubHookLookup.Behaviour.cs.
namespace Tcms.Integration.Persistence;

/// <summary>
/// Instance-level, NO RLS (ERD §0.1 exception list, decided as api_token_lookup was). Answers exactly one question — which company does this hook id belong to — because a delivery arrives before any company context can exist. Holds nothing else: the secret, the project and the repository are read from the RLS-protected github_connection row once the context is open.
/// </summary>
public sealed partial class GithubHookLookup
{
    private GithubHookLookup()
    {
    }

    public Guid HookId { get; private set; }

    /// <summary>
    /// A target, never a discriminator.
    /// </summary>
    public Guid CompanyId { get; private set; }
}
