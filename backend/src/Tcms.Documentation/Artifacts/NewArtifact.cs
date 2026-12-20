namespace Tcms.Documentation.Artifacts;

/// <summary>A registration that passed <see cref="ArtifactRules"/>: trimmed, and carrying only the target its kind takes.</summary>
internal sealed record NewArtifact(
    string Scope,
    Guid? PlanId,
    string Kind,
    string Category,
    string Title,
    string? Description,
    Guid? DocPageId,
    string? ExternalUrl,
    Guid? ReportArtifactId,
    bool WriteOnce);
