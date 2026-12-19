namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// What the analytics isolation tests stand on (plan 031 Q3): Acme with a project, a Test Engineer on it and release
/// <c>2.4</c>; Rival with a project of its own.
/// </summary>
public sealed record AnalyticsIsolationWorld(Guid Acme, Guid Project, Guid RivalProject, Guid Release, Guid Dana);
