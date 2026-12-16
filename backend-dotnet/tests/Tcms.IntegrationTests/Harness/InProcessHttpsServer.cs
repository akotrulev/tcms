using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// A Kestrel server in this process, on a free port, speaking HTTPS with a certificate from
/// <see cref="TestCertificateAuthority"/> — the transport under <see cref="StubOidcIssuer"/> and <see cref="StubGithub"/>.
/// The Java <c>StubIssuer</c> used the JDK's <c>HttpServer</c> over plain HTTP; this one needs no https exemption
/// in the backend (plan 026 D14).
/// </summary>
public sealed class InProcessHttpsServer : IAsyncDisposable
{
    private readonly WebApplication app;

    private InProcessHttpsServer(WebApplication app, Uri origin)
    {
        this.app = app;
        Origin = origin;
    }

    /// <summary><c>https://{host the backend sees}:{port}</c>, no trailing slash.</summary>
    public Uri Origin { get; }

    /// <summary>Starts a server whose routes <paramref name="map"/> adds, reachable by <paramref name="target"/>'s backend.</summary>
    public static async Task<InProcessHttpsServer> StartAsync(Target target, Action<WebApplication> map, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(map);
        var certificate = TestCertificateAuthority.ForThisRun.IssueServerCertificate().Certificate;
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(kestrel =>
            kestrel.Listen(target.DoubleListenAddress, 0, listen => listen.UseHttps(certificate)));
        var app = builder.Build();
        map(app);
        await app.StartAsync(cancellationToken);
        var bound = new Uri(app.Services.GetRequiredService<IServer>().Features.GetRequiredFeature<IServerAddressesFeature>().Addresses.Single());
        return new InProcessHttpsServer(app, new Uri($"https://{target.HostSeenByTheBackend}:{bound.Port}"));
    }

    public async ValueTask DisposeAsync()
    {
        await app.StopAsync();
        await app.DisposeAsync();
    }
}
