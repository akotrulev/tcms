namespace Tcms.Identity.Persistence;

/// <summary>
/// The built-in roles' ids, seeded by <c>V1__initial_schema.sql</c> and <c>V16__two_project_roles.sql</c>.
/// Read-only reference data: no factory, no transition. Code checks permissions, never these ids, except where a role
/// is the subject (granting, the baseline).
/// </summary>
public sealed partial class Role
{
    public static readonly Guid InstanceAdminId = new("10000000-0000-4000-8000-000000000001");

    public static readonly Guid CompanyAdminId = new("10000000-0000-4000-8000-000000000002");

    public static readonly Guid AutomationServiceId = new("10000000-0000-4000-8000-000000000005");

    /// <summary>The <c>company:read</c> baseline every member holds; never shown on the wire (V15).</summary>
    public static readonly Guid CompanyMemberId = new("10000000-0000-4000-8000-000000000007");

    public static readonly Guid AgentId = new("10000000-0000-4000-8000-000000000008");

    /// <summary>Runs a project. Given to a person, on one project.</summary>
    public static readonly Guid ManagerId = new("10000000-0000-4000-8000-000000000012");

    /// <summary>Does a project's work; company-wide it is Member on every project.</summary>
    public static readonly Guid MemberId = new("10000000-0000-4000-8000-000000000013");
}
