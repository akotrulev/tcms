using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Configuration;
using Tcms.Auth.Ldap;
using Tcms.Auth.Limits;
using Tcms.Auth.Oidc;
using Tcms.Auth.Social;
using Tcms.Auth.Sso;
using Tcms.Identity;
using Tcms.Tenancy;

namespace Tcms.Auth;

public static class AuthServiceCollectionExtensions
{
    /// <summary>
    /// The Java <c>auth</c> module: its mappings (<c>sso_login_attempt</c>, <c>social_login_attempt</c>), the session and
    /// API-token authentication schemes behind one policy scheme, the password sign-in and account services, the limits,
    /// and their options — <see cref="JwtOptions"/> from <c>Tcms:Auth:Jwt</c> (the secret required, no default; plan 026
    /// D4) and <see cref="RateLimitOptions"/> from <c>Tcms:RateLimit</c>, both validated on start. Expects
    /// <c>AddTcmsIdentity()</c> and <c>AddTcmsTenancy()</c>.
    /// </summary>
    /// <remarks>
    /// The federated flows (plan 026 B4) are singletons over <see cref="ChildScopes"/> — a pre-authentication read opens its
    /// own instance or company scope (D24) — except the social sign-in, which is scoped and runs in the instance scope its
    /// caller opens.
    /// </remarks>
    public static IServiceCollection AddTcmsAuth(this IServiceCollection services)
    {
        services.RegisterModule(typeof(AuthServiceCollectionExtensions).Assembly);
        services.AddOptions<JwtOptions>().BindConfiguration(JwtOptions.SectionName).ValidateOnStart();
        services.AddSingleton<IValidateOptions<JwtOptions>, JwtOptionsValidator>();
        services.AddOptions<RateLimitOptions>().BindConfiguration(RateLimitOptions.SectionName).ValidateOnStart();
        services.AddSingleton<IValidateOptions<RateLimitOptions>, RateLimitOptionsValidator>();
        services.AddSingleton<SessionTokens>();
        services.AddSingleton<SessionEpochs>();
        services.AddSingleton<AssistTokens>();
        services.TryAddSingleton<IAssistantCredentials>(provider => provider.GetRequiredService<AssistTokens>());
        services.AddSingleton<ApiTokenAuthenticator>();
        services.AddSingleton<AbuseLog>();
        services.AddSingleton<SignInGuard>();
        services.AddSingleton<TokenRateLimiter>();
        services.AddSingleton<PublicRouteLimitMiddleware>();
        services.AddSingleton<TcmsAuthenticationMiddleware>();
        services.AddSingleton<TokenRateLimitMiddleware>();
        services.AddScoped<PasswordSignIn>();
        services.AddScoped<CurrentUserService>();
        services.AddScoped<AccountSecurityService>();
        services.AddAuthentication(AuthSchemes.Default)
            .AddPolicyScheme(AuthSchemes.Default, displayName: null, options => options.ForwardDefaultSelector = context =>
            {
                var bearer = BearerCredential.Of(context.Request);
                if (ApiTokenSecrets.LooksLikeApiToken(bearer))
                {
                    return AuthSchemes.ApiToken;
                }

                return context.RequestServices.GetRequiredService<AssistTokens>().Claims(bearer)
                    ? AuthSchemes.Assistant
                    : AuthSchemes.Session;
            })
            .AddScheme<AuthenticationSchemeOptions, SessionBearerHandler>(AuthSchemes.Session, configureOptions: null)
            .AddScheme<AuthenticationSchemeOptions, ApiTokenHandler>(AuthSchemes.ApiToken, configureOptions: null)
            .AddScheme<AuthenticationSchemeOptions, AssistBearerHandler>(AuthSchemes.Assistant, configureOptions: null);
        AddFederation(services);
        return services;
    }

    /// <summary>
    /// SSO, directory and social sign-in (plan 026 B4). Every outbound call — discovery, JWKS, token exchange, GitHub —
    /// goes through one named client bounded by <see cref="OidcOptions"/>' two timeouts, with redirects off (a 3xx from an
    /// issuer is a refusal, not a hop) and no retry handler: an authorization code is single-use, so the exchange is not
    /// idempotent.
    /// </summary>
    private static void AddFederation(IServiceCollection services)
    {
        services.AddOptions<OidcOptions>()
            .BindConfiguration(OidcOptions.SectionName)
            .Configure<IConfiguration>((options, configuration) =>
            {
                if (configuration[OidcOptions.SpaBaseUrlKey] is { Length: > 0 } spa && Uri.TryCreate(spa, UriKind.Absolute, out var origin))
                {
                    options.SpaBaseUrl = origin;
                }
            })
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<OidcOptions>, OidcOptionsValidator>();
        services.AddOptions<LdapOptions>().BindConfiguration(LdapOptions.SectionName).ValidateOnStart();
        services.AddSingleton<IValidateOptions<LdapOptions>, LdapOptionsValidator>();
        services.AddOptions<SocialOptions>().BindConfiguration(SocialOptions.SectionName).ValidateOnStart();
        services.AddSingleton<IValidateOptions<SocialOptions>, SocialOptionsValidator>();
        services.AddHttpClient(OidcHttp.ClientName)
            .ConfigurePrimaryHttpMessageHandler(provider => new SocketsHttpHandler
            {
                ConnectTimeout = provider.GetRequiredService<IOptions<OidcOptions>>().Value.ConnectTimeout,
                AllowAutoRedirect = false,
            })
            .ConfigureHttpClient((provider, client) =>
                client.Timeout = provider.GetRequiredService<IOptions<OidcOptions>>().Value.ReadTimeout);
        services.AddSingleton<OidcDiscovery>();
        services.AddSingleton<OidcClient>();
        services.AddSingleton<OidcIdTokenVerifier>();
        services.AddSingleton<GithubUserClient>();
        services.AddSingleton<BindThrottle>();
        services.AddSingleton<LdapDirectory>();
        services.AddSingleton<SsoLoginService>();
        services.AddSingleton<LdapLoginService>();
        services.TryAddScoped<ISocialLoginService, SocialLoginService>();
        services.TryAddSingleton<ISsoLoginAttemptPurge, SsoLoginAttemptPurge>();
        services.AddHostedService<SsoLoginAttemptPurgeService>();
    }

    /// <summary>
    /// The request pipeline's authentication, in the Java filter chain's order: the public <c>/auth</c> routes' limit
    /// (a refused stranger costs no token lookup), then authentication and deny-by-default (which enter the request's
    /// company once, on success), then the per-token rate limit (after authentication, so a deactivated owner's token is
    /// refused rather than counted; before any endpoint, so its 429 changed nothing).
    /// </summary>
    public static IApplicationBuilder UseTcmsAuth(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        app.UseMiddleware<PublicRouteLimitMiddleware>();
        app.UseMiddleware<TcmsAuthenticationMiddleware>();
        app.UseMiddleware<TokenRateLimitMiddleware>();
        return app;
    }
}
