using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Tcms.Auth.Limits;
using Tcms.Auth.Pending;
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
    /// The SSO and social services are still plan 026 Q2's <c>Pending*</c> stand-ins (<see cref="NotImplementedException"/>,
    /// "B4"); B4 replaces each registration with its port.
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
                ApiTokenSecrets.LooksLikeApiToken(BearerCredential.Of(context.Request)) ? AuthSchemes.ApiToken : AuthSchemes.Session)
            .AddScheme<AuthenticationSchemeOptions, SessionBearerHandler>(AuthSchemes.Session, configureOptions: null)
            .AddScheme<AuthenticationSchemeOptions, ApiTokenHandler>(AuthSchemes.ApiToken, configureOptions: null);
        services.TryAddScoped<ISocialLoginService, PendingSocialLoginService>();
        services.TryAddScoped<ISsoLoginAttemptPurge, PendingSsoLoginAttemptPurge>();
        return services;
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
