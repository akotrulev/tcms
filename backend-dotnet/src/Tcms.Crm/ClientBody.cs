namespace Tcms.Crm;

/// <summary>
/// The body of <c>POST /clients</c> and <c>PUT /clients/{clientId}</c> — the Java <c>ClientWriteRequest</c>. Read with every member
/// optional, so a missing name is the field error the service words rather than a binding failure.
/// </summary>
internal sealed record ClientBody(
    string? Name, string? Location, string? Industry, string? Notes, Guid? AccountManagerId, string? Status);
