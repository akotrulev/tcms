// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in UploadLinkLookup.Behaviour.cs.
namespace Tcms.Tracker.Persistence;

/// <summary>
/// Instance-level, NO RLS (ERD §0.1 exception list, decided as api_token_lookup was). Answers exactly one question — which company does this digest belong to — because a link is presented before any company context can exist. Holds no issue, project or user: expiry and use are read from the RLS-protected upload_link row once the context is open.
/// </summary>
public sealed partial class UploadLinkLookup
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private UploadLinkLookup()
    {
    }
#pragma warning restore CS8618

    /// <summary>
    /// SHA-256 of the secret in the link&apos;s URL.
    /// </summary>
    public string TokenHash { get; private set; }

    public Guid LinkId { get; private set; }

    public Guid CompanyId { get; private set; }
}
