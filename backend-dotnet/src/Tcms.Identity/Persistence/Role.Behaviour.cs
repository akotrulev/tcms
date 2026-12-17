namespace Tcms.Identity.Persistence;

/// <summary>
/// The Java <c>Role</c>'s built-in ids, seeded by <c>V1__initial_schema.sql</c>. Read-only reference data: no factory,
/// no transition. Code checks permissions, never these ids, except where a role is the subject (granting, the baseline).
/// </summary>
public sealed partial class Role
{
    public static readonly Guid InstanceAdminId = new("10000000-0000-4000-8000-000000000001");

    public static readonly Guid CompanyAdminId = new("10000000-0000-4000-8000-000000000002");

    public static readonly Guid TestLeadId = new("10000000-0000-4000-8000-000000000003");

    public static readonly Guid TestEngineerId = new("10000000-0000-4000-8000-000000000004");

    public static readonly Guid AutomationServiceId = new("10000000-0000-4000-8000-000000000005");

    public static readonly Guid ViewerId = new("10000000-0000-4000-8000-000000000006");

    /// <summary>The <c>company:read</c> baseline every member holds; never shown on the wire (V15).</summary>
    public static readonly Guid CompanyMemberId = new("10000000-0000-4000-8000-000000000007");

    public static readonly Guid AgentId = new("10000000-0000-4000-8000-000000000008");
}
