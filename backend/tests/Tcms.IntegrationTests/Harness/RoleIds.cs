namespace Tcms.IntegrationTests.Harness;

/// <summary>The built-in roles' ids, from the migrations' reference data.</summary>
public static class RoleIds
{
    public static readonly Guid InstanceAdmin = Guid.Parse("10000000-0000-4000-8000-000000000001");
    public static readonly Guid CompanyAdmin = Guid.Parse("10000000-0000-4000-8000-000000000002");
    public static readonly Guid AutomationService = Guid.Parse("10000000-0000-4000-8000-000000000005");

    /// <summary>The <c>company:read</c> baseline every member holds (V15, absorbed into V1).</summary>
    public static readonly Guid CompanyMember = Guid.Parse("10000000-0000-4000-8000-000000000007");

    /// <summary>The token-only ceiling (V40): listed by <c>GET /roles</c>, never held by a person.</summary>
    public static readonly Guid Agent = Guid.Parse("10000000-0000-4000-8000-000000000008");

    /// <summary>The Account Manager role (V10): a company role holding the client and staffing keys and no money key.</summary>
    public static readonly Guid AccountManager = Guid.Parse("10000000-0000-4000-8000-000000000010");

    /// <summary>The Finance role (V2): a company role holding every money key.</summary>
    public static readonly Guid Finance = Guid.Parse("10000000-0000-4000-8000-000000000011");

    /// <summary>Runs a project (V16): every project key, to a person on one project.</summary>
    public static readonly Guid Manager = Guid.Parse("10000000-0000-4000-8000-000000000012");

    /// <summary>Does a project's work (V16).</summary>
    public static readonly Guid Member = Guid.Parse("10000000-0000-4000-8000-000000000013");
}
