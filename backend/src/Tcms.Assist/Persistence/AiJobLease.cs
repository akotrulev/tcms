// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in AiJobLease.Behaviour.cs.
namespace Tcms.Assist.Persistence;

/// <summary>
/// Instance-level, NO RLS (ERD §0.1 exception list, decided as api_token_lookup was). Answers exactly one question — which company does this lease belong to — because the gateway&apos;s result report carries a secret and a lease id and no session, so a company can only be found from here. Holds nothing else: the job, its project and its payer are read from the RLS-protected ai_job row once the context is open.
/// </summary>
public sealed partial class AiJobLease
{
    private AiJobLease()
    {
    }

    public Guid LeaseId { get; private set; }

    /// <summary>
    /// A target, never a discriminator.
    /// </summary>
    public Guid CompanyId { get; private set; }

    public Guid JobId { get; private set; }
}
