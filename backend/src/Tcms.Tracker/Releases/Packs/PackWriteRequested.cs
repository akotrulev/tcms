namespace Tcms.Tracker.Releases.Packs;

/// <summary>This module's reading of <c>tracker.pack_write_requested</c>, which it raises. The member names are a wire format.</summary>
/// <param name="RequestedBy">The person who asked, or null when the product did.</param>
/// <param name="Unattended">Whether the project's server agent may run it.</param>
internal sealed record PackWriteRequested(
    Guid ProjectId, Guid ReleaseId, IReadOnlyList<PackWritePart> Parts, Guid? RequestedBy, bool Unattended)
{
    public const string Aggregate = "release";
}
