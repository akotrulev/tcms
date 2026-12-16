namespace Tcms.Identity.Pending;

/// <summary>Plan 026 Q1's stand-in for B2's catalogue.</summary>
internal sealed class PendingPermissionCatalogue : IPermissionCatalogue
{
    public IReadOnlyCollection<string> Keys => throw new NotImplementedException("B2");
}
