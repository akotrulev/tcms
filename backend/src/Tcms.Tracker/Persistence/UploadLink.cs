using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in UploadLink.Behaviour.cs.
namespace Tcms.Tracker.Persistence;

/// <summary>
/// One-time permission to send one file to one issue, or to one project when issue_id is NULL, for a caller that holds no session: a hosted assistant. The secret itself is stored nowhere; upload_link_lookup holds its digest.
/// </summary>
public sealed partial class UploadLink : ICompanyOwned
{
    private UploadLink()
    {
    }

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ProjectId { get; private set; }

    public Guid? IssueId { get; private set; }

    /// <summary>
    /// Who issued the link, and so whose draft the uploaded file becomes.
    /// </summary>
    public Guid CreatedBy { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime ExpiresAt { get; private set; }

    /// <summary>
    /// Set once, in the transaction that stores the file. A link with a value here is spent.
    /// </summary>
    public DateTime? UsedAt { get; private set; }
}
