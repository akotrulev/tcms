namespace Tcms.IntegrationTests.Harness;

/// <summary>An account seeded into a company: who it is, where, and what it signs in with (empty when it cannot).</summary>
public sealed record SeededAccount(Guid CompanyId, Guid UserId, string Email, string Password);
