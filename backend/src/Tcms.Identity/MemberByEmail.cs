namespace Tcms.Identity;

/// <summary>A member of one company found by address, under the name that company shows for them.</summary>
public sealed record MemberByEmail(Guid UserId, string Email, string DisplayName);
