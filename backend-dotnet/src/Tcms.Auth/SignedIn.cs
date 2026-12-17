namespace Tcms.Auth;

/// <summary>A verified sign-in (the Java <c>AuthenticationService.Authenticated</c>).</summary>
/// <param name="CompanyId">The session's company; null for an account with no ACTIVE membership.</param>
internal sealed record SignedIn(Guid UserId, Guid? CompanyId, Session Session);
