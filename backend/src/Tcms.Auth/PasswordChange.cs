namespace Tcms.Auth;

/// <param name="Rejection">The policy's reason, for <see cref="PasswordChangeOutcome.Unacceptable"/> only.</param>
internal sealed record PasswordChange(PasswordChangeOutcome Outcome, string? Rejection = null);
