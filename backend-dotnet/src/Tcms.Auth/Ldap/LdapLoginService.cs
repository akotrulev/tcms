using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Tcms.Auth.Sso;
using AuthResult = Tcms.Http.Contract.AuthResult;
using Tcms.Http.Telemetry;
using Tcms.Identity;
using Tcms.Identity.Persistence;
using Tcms.Tenancy.Persistence;
using Tcms.Tenancy;

namespace Tcms.Auth.Ldap;

/// <summary>
/// Directory sign-in: an address and a password against a company's LDAP provider — the Java <c>LdapLoginService</c>.
/// </summary>
/// <remarks>
/// <para><b>Where the company comes from</b>: the provider id in the path, resolved by the database function before any
/// company is open; never the address, a header or a parameter.</para>
/// <para><b>One refusal</b>: unknown, disabled or non-directory provider, throttled, wrong password, unreachable directory,
/// no account. A sign-in that a directory proved and TCMS refuses (no JIT, or JIT off) is still a refusal: proving who you
/// are to your own directory gives no account here.</para>
/// </remarks>
internal sealed partial class LdapLoginService(
    ChildScopes scopes,
    LdapDirectory directory,
    BindThrottle throttle,
    ProviderSecrets secrets,
    SessionTokens tokens,
    ILogger<LdapLoginService> logger)
{
    /// <returns>The session and its holder described in that company, or null.</returns>
    public async Task<AuthResult?> SignInAsync(Guid providerId, string email, string password, bool rememberMe, CancellationToken cancellationToken)
    {
        using var activity = AuthTelemetry.Source.StartActivity(AuthTelemetry.LdapBindSpan);
        activity?.SetTag(TelemetryAttributes.Method, AuthTelemetry.MethodLdap);
        if (!throttle.MayBind(providerId, email))
        {
            LogThrottled(logger, providerId);
            AuthTelemetry.CountSignIn(activity, AuthTelemetry.MethodLdap, AuthTelemetry.OutcomeThrottled);
            return null;
        }

        var resolved = await scopes.InInstanceAsync(services =>
            ProviderResolution.ForProviderAsync(services.GetRequiredService<TcmsDbContext>(), providerId, cancellationToken));
        if (resolved is not { Enabled: true })
        {
            LogRefused(logger, providerId);
            AuthTelemetry.CountSignIn(activity, AuthTelemetry.MethodLdap, AuthTelemetry.OutcomeRefused);
            return null;
        }

        activity?.SetTag(TelemetryAttributes.CompanyId, resolved.CompanyId);
        var result = await scopes.InCompanyAsync(
            resolved.CompanyId,
            services => CompleteAsync(services, providerId, resolved.CompanyId, email, password, rememberMe, activity, cancellationToken));
        AuthTelemetry.CountSignIn(activity, AuthTelemetry.MethodLdap, result is null ? AuthTelemetry.OutcomeRefused : AuthTelemetry.OutcomeSuccess);
        return result;
    }

    private async Task<AuthResult?> CompleteAsync(
        IServiceProvider services, Guid providerId, Guid companyId, string email, string password, bool rememberMe, Activity? activity,
        CancellationToken cancellationToken)
    {
        var provider = await services.GetRequiredService<TcmsDbContext>().Set<IdentityProvider>()
            .SingleOrDefaultAsync(row => row.Id == providerId && row.Enabled, cancellationToken);
        if (provider is not { IsDirectory: true, UserSearchBase: { } searchBase, UserSearchFilter: { } filter, UserIdAttribute: { } idAttribute })
        {
            return null;
        }

        var entry = await directory.AuthenticateAsync(
            new LdapTarget(
                provider.IssuerUri, provider.StartTls, provider.BindDn, secrets.Open(provider.BindPasswordEncrypted), searchBase, filter,
                idAttribute, provider.EmailAttribute, provider.DisplayNameAttribute),
            email,
            password,
            cancellationToken);
        if (entry is null)
        {
            throttle.RecordFailure(providerId, email);
            return null;
        }

        throttle.RecordSuccess(providerId, email);
        var resolution = await services.GetRequiredService<IFederatedIdentityService>().ResolveAsync(
            provider, new FederatedClaims(entry.Subject, entry.Email, EmailVerified: true, entry.DisplayName), cancellationToken);
        if (resolution is not FederatedResolution.Resolved resolved
            || await services.GetRequiredService<IAppUserRepository>().FindByIdAsync(resolved.UserId, cancellationToken) is not { } user)
        {
            return null;
        }

        activity?.SetTag(TelemetryAttributes.UserId, user.Id);
        LogSignedIn(logger, user.Id, companyId);
        var session = tokens.Issue(user.Id, companyId, user.PermissionVersion, rememberMe);
        return new AuthResult(
            session.ExpiresAt,
            session.Token,
            await services.GetRequiredService<CurrentUserService>().DescribeAsync(user.Id, companyId, cancellationToken));
    }

    /// <remarks>Refused without contacting the directory: every failed bind counts against the customer's own lockout.</remarks>
    [LoggerMessage(Level = LogLevel.Information, Message = "Directory sign-in refused for provider {ProviderId} before binding: too many failures")]
    private static partial void LogThrottled(ILogger logger, Guid providerId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Directory sign-in refused for provider {ProviderId}")]
    private static partial void LogRefused(ILogger logger, Guid providerId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Signed in user {UserId} via directory with active company {CompanyId}")]
    private static partial void LogSignedIn(ILogger logger, Guid userId, Guid companyId);
}
