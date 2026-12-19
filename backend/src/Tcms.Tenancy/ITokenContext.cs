namespace Tcms.Tenancy;

/// <summary>
/// The API token the current DI scope is authenticated by, if any — <see cref="ICompanyContext"/>'s shape for the other
/// half of "who is asking" (the Java <c>TokenContext</c>). Read to bound (the permission evaluator, the rate limit) and to
/// attribute; never to grant.
/// </summary>
public interface ITokenContext
{
    /// <summary>The token, or null for a session or an anonymous request.</summary>
    ApiTokenPrincipal? Token { get; }
}
