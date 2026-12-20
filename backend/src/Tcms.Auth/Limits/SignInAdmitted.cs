namespace Tcms.Auth.Limits;

/// <summary>Admitted: verify the password, and report a success through <paramref name="Pass"/>; a failure needs no report.</summary>
internal sealed record SignInAdmitted(SignInPass Pass) : SignInAdmission;
