namespace Tcms.IntegrationTests.Harness;

/// <summary>One project of one company, with both sets of defaults seeded: where the reporting tests stage their rows.</summary>
public sealed record ReportingProject(Guid Company, Guid Project);
