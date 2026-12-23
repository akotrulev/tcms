using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in Project.Behaviour.cs.
namespace Tcms.Project.Persistence;

/// <summary>
/// A FULL CLIENT PROJECT — an entire product or engagement under test (&quot;Globex Online Banking&quot;), not a feature area. Feature-level structure lives in the Feature classification dimension and the suite tree. This granularity is why a project grant is significant and why company membership deliberately conveys no project visibility (plan §1, §6b).
/// </summary>
public sealed partial class Project : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private Project()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    /// <summary>
    /// 2-10 uppercase alphanumerics, immutable, unique per company. Suggested from the name at creation. Used in URLs and labels — NOT inside display keys, which are company-scoped (§6t).
    /// </summary>
    public string Key { get; private set; }

    public string Name { get; private set; }

    public string? Description { get; private set; }

    public DateTime? ArchivedAt { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public long LockVersion { get; private set; }

    /// <summary>
    /// The client this project is for, or NULL for internal work — D1, where a Client is an attribute of a Project rather than a level of the hierarchy. Ships in V2 with NO foreign key and NO reader: the client table belongs to module Mc, which adds the constraint and the entity mapping together. A project with no client is not incomplete; nothing renders it as missing.
    /// </summary>
    public Guid? ClientId { get; private set; }

    /// <summary>
    /// The design-token name (project-1 .. project-8) of the colour this project&apos;s key chip is drawn in. A token and not a hex so the palette can be re-tuned without a migration. Assigned by the server when a create sends none; set through PUT /projects/{id}/color (plan 023 D17).
    /// </summary>
    public string Color { get; private set; }

    /// <summary>
    /// The first day of the AI share baseline. A project that existed before this column has the day of the upgrade.
    /// </summary>
    public DateOnly AiShareFrom { get; private set; }
}
