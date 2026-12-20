namespace Tcms.IntegrationTests.Harness;

/// <summary>An <c>app_user</c> row's status (<c>ACTIVE</c>, <c>INVITED</c>, <c>DEACTIVATED</c>), stored hash and <c>pv</c>.</summary>
public sealed record AccountRow(string Status, string? PasswordHash, int PermissionVersion);
