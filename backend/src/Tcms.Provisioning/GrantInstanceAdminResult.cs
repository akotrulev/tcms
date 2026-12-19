namespace Tcms.Provisioning;

/// <summary>What <c>grant-instance-admin</c> found: each outcome needs a different next step from the operator.</summary>
internal abstract record GrantInstanceAdminResult
{
    private GrantInstanceAdminResult()
    {
    }

    /// <param name="Active">False for an account that has not accepted its invitation: the grant is inert until it does.</param>
    public sealed record Granted(Guid UserId, string CanonicalName, bool Active) : GrantInstanceAdminResult;

    /// <summary>Nothing was written and nothing needed to be.</summary>
    public sealed record AlreadyHeld(Guid UserId, bool Active) : GrantInstanceAdminResult;

    public sealed record NoSuchUser : GrantInstanceAdminResult;

    /// <summary>
    /// Refused although the grant would be inert today: it would confer everything the moment anyone reactivated the
    /// account, with no second look.
    /// </summary>
    public sealed record UserDeactivated : GrantInstanceAdminResult;
}
