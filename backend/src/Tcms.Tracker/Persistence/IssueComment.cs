using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in IssueComment.Behaviour.cs.
namespace Tcms.Tracker.Persistence;

public sealed partial class IssueComment : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private IssueComment()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid IssueId { get; private set; }

    public string Body { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTime? EditedAt { get; private set; }

    /// <summary>
    /// The source system&apos;s own author string for an imported comment whose author matched no app_user by email — j.arnold@old-vendor.test. NEVER SET TOGETHER WITH created_by, so no screen has to choose between them. import-report.html&apos;s People panel is the promise: an unmatched author is preserved as text rather than reassigned to somebody who did not write it. NOT a prefix on the body, which would edit somebody&apos;s words to carry metadata and would come back out as content in the next export.
    /// </summary>
    public string? ExternalAuthor { get; private set; }
}
