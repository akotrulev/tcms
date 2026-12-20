namespace Tcms.IntegrationTests.Acceptance.Media;

/// <summary>A seeded person, the company their session is for, and that session.</summary>
public sealed record MediaPerson(Guid Id, Guid CompanyId, string Session);
