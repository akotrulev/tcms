using Tcms.Documentation.Persistence;

namespace Tcms.Documentation.Artifacts;

/// <summary>What the database says about the ids a registration names; an id it does not send is answered "no".</summary>
/// <param name="PlanExists">The plan is this project's, deleted or not.</param>
/// <param name="PageIsLive">The page is this project's and not deleted.</param>
/// <param name="ReportArtifactId">What the named report job of this project rendered, or null.</param>
/// <param name="Replaced">The artifact of this project the registration supersedes, or null.</param>
internal sealed record ArtifactFacts(bool PlanExists, bool PageIsLive, Guid? ReportArtifactId, Artifact? Replaced);
