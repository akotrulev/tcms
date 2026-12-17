namespace Tcms.Repository.Cases;

/// <summary><c>PUT …/status</c>'s body: the status as the caller spelled it, so an unknown one is a field error and not a bind failure.</summary>
internal sealed record CaseStatusBody(string? Status);
