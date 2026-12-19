namespace Tcms.Documentation.Artifacts;

/// <summary>
/// <c>ArtifactInput</c> as it is read: every member nullable and every enum a string, so an absent title or a mistyped kind is a
/// named field error and not a failure to read the body.
/// </summary>
internal sealed record ArtifactBody(
    string? Scope,
    Guid? PlanId,
    string? Category,
    string? Kind,
    string? Title,
    string? Description,
    Guid? DocPageId,
    string? Url,
    Guid? ReportJobId,
    bool? WriteOnce,
    Guid? Supersedes);

/// <summary>The <c>artifact</c> part of an upload, <c>ArtifactFileInput</c>: a registration whose target is the bytes beside it.</summary>
internal sealed record ArtifactFileBody(
    string? Scope, Guid? PlanId, string? Category, string? Title, string? Description, bool? WriteOnce, Guid? Supersedes)
{
    public ArtifactBody AsRegistration() =>
        new(Scope, PlanId, Category, Persistence.ArtifactKinds.File, Title, Description, null, null, null, WriteOnce, Supersedes);
}

/// <summary><c>ArtifactEditInput</c> as it is read; see <see cref="ArtifactBody"/>. There is no scope here to send.</summary>
internal sealed record ArtifactEditBody(string? Title, string? Category, string? Description);

/// <summary><c>ArtifactStatusInput</c> as it is read.</summary>
internal sealed record ArtifactStatusBody(string? Status);
