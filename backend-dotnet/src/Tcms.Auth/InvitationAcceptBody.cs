namespace Tcms.Auth;

/// <summary>
/// <c>POST /auth/invitations/{token}/accept</c>'s body (an inline schema in the contract): the chosen password, or none
/// when the account already has one.
/// </summary>
internal sealed record InvitationAcceptBody(string? Password);
