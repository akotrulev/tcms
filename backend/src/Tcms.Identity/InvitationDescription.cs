namespace Tcms.Identity;

/// <summary>The pre-acceptance screen's facts — the Java <c>InvitationService.InvitationPreview</c>.</summary>
public sealed record InvitationDescription(string Email, string DisplayName, bool PasswordRequired);
