using Tcms.Documentation.Artifacts;
using Tcms.Documentation.Persistence;

namespace Tcms.Documentation.UnitTests.Artifacts;

/// <summary>Registered rows made without a database.</summary>
internal static class ArtifactRows
{
    public static readonly Guid Company = new("ac000000-0000-4000-8000-00000000000a");
    public static readonly Guid Actor = new("ac000000-0000-4000-8000-000000000001");
    public static readonly Guid Replacement = new("ac000000-0000-4000-8000-000000000002");
    public static readonly Guid Plan = new("ac000000-0000-4000-8000-000000000003");
    public static readonly Guid Id = new("ac001000-0000-4000-8000-000000000001");
    public static readonly Guid Project = new("ac002000-0000-4000-8000-000000000001");
    public static readonly DateTimeOffset Now = new(2026, 8, 15, 9, 0, 0, TimeSpan.Zero);

    public static Artifact Registered(
        string scope = ArtifactScopes.Project, Guid? planId = null, string? url = "https://docs.example.test/strategy", Guid? report = null) =>
        Artifact.Register(
            Id,
            Company,
            Project,
            new NewArtifact(
                scope, planId, ArtifactKinds.ExternalUrl, "Compliance", "Test strategy", null, null, url, report, false),
            null,
            Actor,
            null,
            Now.AddDays(-1));
}
