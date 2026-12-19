namespace Tcms.Auth.Limits;

/// <summary>Refused before anything was verified.</summary>
/// <param name="Limit">Which bound refused — <see cref="SignInGuard.AccountLimit"/>, <see cref="SignInGuard.AddressLimit"/>
/// or <see cref="SignInGuard.GlobalLimit"/> — for the log and the metric, never for the response.</param>
internal sealed record SignInRefused(TimeSpan RetryAfter, string Limit) : SignInAdmission;
