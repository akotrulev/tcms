namespace Tcms.Crm;

/// <summary>The body of the two contact writes — the Java <c>ClientContactWriteRequest</c>. Four fields, none of them a credential.</summary>
internal sealed record ClientContactBody(string? Name, string? Role, string? Email, string? Phone);
