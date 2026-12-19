namespace Tcms.Documentation.Persistence;

/// <summary><c>artifact.status</c>, as <c>V1</c> spells it. <see cref="Superseded"/> is written by registering a replacement and by nothing else.</summary>
internal static class ArtifactStatuses
{
    public const string Active = "ACTIVE";
    public const string Superseded = "SUPERSEDED";
    public const string Archived = "ARCHIVED";
}
