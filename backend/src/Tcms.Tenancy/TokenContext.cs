namespace Tcms.Tenancy;

/// <summary>
/// The scoped <see cref="ITokenContext"/>, entered once by API-token authentication. The Java one was a
/// <c>ThreadLocal</c> behind a restoring scope guard; here the DI scope is the guard, as for <see cref="CompanyContext"/>
/// (plan 025 §5), so a token can never be inherited by the next request or by background work.
/// </summary>
public sealed class TokenContext : ITokenContext
{
    public ApiTokenPrincipal? Token { get; private set; }

    /// <summary>Authenticates the rest of the scope by <paramref name="token"/>.</summary>
    /// <exception cref="InvalidOperationException">The scope already has a token.</exception>
    public void Enter(ApiTokenPrincipal token)
    {
        ArgumentNullException.ThrowIfNull(token);
        if (Token is not null)
        {
            throw new InvalidOperationException(
                "This scope is already authenticated by an API token. It is set once, when the request is authenticated.");
        }

        Token = token;
    }
}
