namespace Tcms.Tracker.Persistence;

/// <summary>The index in front of an <see cref="UploadLink"/>, read before any company is known.</summary>
public sealed partial class UploadLinkLookup
{
    internal static UploadLinkLookup For(string tokenHash, UploadLink link) =>
        new() { TokenHash = tokenHash, LinkId = link.Id, CompanyId = link.CompanyId };
}
