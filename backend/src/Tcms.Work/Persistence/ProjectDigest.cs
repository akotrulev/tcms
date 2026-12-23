using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in ProjectDigest.Behaviour.cs.
namespace Tcms.Work.Persistence;

/// <summary>
/// At most one a project (plan 049): a later write replaces it. The unique constraint also serves the read.
/// </summary>
public sealed partial class ProjectDigest : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private ProjectDigest()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ProjectId { get; private set; }

    /// <summary>
    /// Plain text: no markup or link is made from it.
    /// </summary>
    public string Body { get; private set; }

    /// <summary>
    /// The start of the period the text is about.
    /// </summary>
    public DateTime PeriodFrom { get; private set; }

    /// <summary>
    /// The end of that period.
    /// </summary>
    public DateTime PeriodTo { get; private set; }

    /// <summary>
    /// SERVER_AGENT, or PERSON when somebody ran it on their own key.
    /// </summary>
    public string Payer { get; private set; }

    public DateTime WrittenAt { get; private set; }

    /// <summary>
    /// The user of the credential that wrote it.
    /// </summary>
    public Guid WrittenBy { get; private set; }
}
