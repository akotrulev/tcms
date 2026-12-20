namespace Tcms.Auth;

/// <summary>The Java <c>AccountSecurityService.PasswordChange</c> cases.</summary>
internal enum PasswordChangeOutcome
{
    Changed,

    /// <summary><c>currentPassword</c> is wrong, or null on an account that has one: 400.</summary>
    WrongCurrent,

    /// <summary>The new password fails the invitation-accept rules: 422, with the reason.</summary>
    Unacceptable,
}
