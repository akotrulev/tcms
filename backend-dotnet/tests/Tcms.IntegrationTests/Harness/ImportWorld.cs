namespace Tcms.IntegrationTests.Harness;

/// <summary>One import test's company, project and person: the person's session on the fixture's host.</summary>
public sealed record ImportWorld(Guid CompanyId, Guid ProjectId, Guid UserId, string Session);
