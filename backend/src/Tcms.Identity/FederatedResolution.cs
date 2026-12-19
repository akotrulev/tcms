namespace Tcms.Identity;

/// <summary>Who signed in, or that nobody did — the Java <c>FederatedIdentityService.Resolution</c>.</summary>
public abstract record FederatedResolution
{
    private FederatedResolution()
    {
    }

    /// <summary>One value for every cause: there is no reason field, so no later edit can leak one by filling it in.</summary>
    public sealed record Refused : FederatedResolution;

    /// <param name="Provisioned">This sign-in is what created the account.</param>
    public sealed record Resolved(Guid UserId, bool Provisioned) : FederatedResolution;
}
