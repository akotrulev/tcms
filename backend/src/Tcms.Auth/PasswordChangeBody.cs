namespace Tcms.Auth;

/// <summary>
/// <c>PasswordChangeInput</c> read with both members nullable, so a <c>null</c> <c>newPassword</c> is seen and refused
/// rather than trusted to the generated record's non-null declaration. <c>currentPassword: null</c> is a statement ("this
/// account has none"), checked against the account.
/// </summary>
internal sealed record PasswordChangeBody(string? CurrentPassword, string? NewPassword);
