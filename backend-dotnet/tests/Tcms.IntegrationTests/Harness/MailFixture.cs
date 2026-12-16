using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using MimeKit;
using RestSharp;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// A real SMTP relay that keeps what it receives — GreenMail, the server the Java <c>InvitationMailTest</c> ran
/// in-process, here as the <c>greenmail/standalone:2.1.18</c> container (pinned by tag from Docker Hub). The .NET host
/// sends to it through <see cref="HostSettings"/> (<c>Tcms:Mail:Host</c>, <c>Tcms:Mail:Port</c>, plan 026 §5); the suite
/// reads a recipient's mailbox over GreenMail's REST API and decodes each message with MimeKit.
/// </summary>
/// <remarks>
/// <para>Authentication is off, so any sender may relay to any address. Tests share the container and never a
/// mailbox: each sends to an address of its own and reads only that address, so nothing is purged.</para>
/// <para>The body is read decoded, never in its wire form: the relay stores it quoted-printable, where the token's
/// <c>=</c> arrives as <c>=3D</c> and a long link is split by soft line breaks (the Java test's own warning).</para>
/// <para>An invitation mail is sent before the request or service call that issued it returns (plan 026 D16), so a
/// mailbox is read once, with no wait.</para>
/// </remarks>
public sealed class MailFixture : IAsyncDisposable
{
    public const string Image = "greenmail/standalone:2.1.18";

    private const int SmtpPort = 3025;
    private const int ApiPort = 8080;

    private static readonly System.Text.RegularExpressions.Regex InvitationLink =
        new(@"[?&]token=(?<token>[^\s&]+)", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    private readonly IContainer container;
    private readonly RestClient api;

    private MailFixture(IContainer container)
    {
        this.container = container;
        api = new RestClient(new RestClientOptions(new Uri($"http://{container.Hostname}:{container.GetMappedPublicPort(ApiPort)}"))
        {
            ThrowOnAnyError = false,
        });
    }

    /// <summary>The host settings that point the .NET mailer at this relay.</summary>
    public IReadOnlyList<(string Key, string Value)> HostSettings =>
    [
        ("Tcms:Mail:Host", container.Hostname),
        ("Tcms:Mail:Port", container.GetMappedPublicPort(SmtpPort).ToString(System.Globalization.CultureInfo.InvariantCulture)),
    ];

    /// <summary>
    /// Settings naming a relay nobody answers on: a loopback port the OS handed out and that was closed again — what
    /// a configured relay that is down looks like to the sender.
    /// </summary>
    public static IReadOnlyList<(string Key, string Value)> DeadRelaySettings()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return
        [
            ("Tcms:Mail:Host", IPAddress.Loopback.ToString()),
            ("Tcms:Mail:Port", port.ToString(System.Globalization.CultureInfo.InvariantCulture)),
        ];
    }

    public static async Task<MailFixture> StartAsync(CancellationToken cancellationToken)
    {
        var container = new ContainerBuilder(Image)
            .WithEnvironment("GREENMAIL_OPTS", "-Dgreenmail.setup.test.smtp -Dgreenmail.hostname=0.0.0.0 -Dgreenmail.auth.disabled")
            .WithPortBinding(SmtpPort, true)
            .WithPortBinding(ApiPort, true)
            .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(request => request
                .ForPort(ApiPort)
                .ForPath("/api/service/readiness")))
            .Build();
        await container.StartAsync(cancellationToken);
        return new MailFixture(container);
    }

    /// <summary>Every message <paramref name="address"/> has received, oldest first; none is an empty list.</summary>
    public async Task<IReadOnlyList<ReceivedMail>> ReceivedByAsync(string address, CancellationToken cancellationToken)
    {
        var response = await api.ExecuteAsync(
            new RestRequest($"/api/user/{Uri.EscapeDataString(address)}/messages/INBOX"), cancellationToken);
        if (response.StatusCode == HttpStatusCode.BadRequest && (response.Content ?? string.Empty).Contains("not found", StringComparison.Ordinal))
        {
            return [];
        }

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GreenMail mailbox of {address}: {response.Content}");
        using var messages = JsonDocument.Parse(response.Content ?? "[]");
        var received = new List<ReceivedMail>();
        foreach (var message in messages.RootElement.EnumerateArray())
        {
            received.Add(await DecodeAsync(message.GetProperty("mimeMessage").GetString() ?? string.Empty, cancellationToken));
        }

        return received;
    }

    /// <summary>
    /// The invitation token in the one message <paramref name="address"/> received — the secret exists only there, so
    /// this is the only place a test can obtain it (the Java test read it off its mock).
    /// </summary>
    public async Task<string> InvitationTokenSentToAsync(string address, CancellationToken cancellationToken)
    {
        var received = await ReceivedByAsync(address, cancellationToken);
        Assert.That(received, Has.Count.EqualTo(1), $"invitation mail to {address}");
        var link = InvitationLink.Match(received[0].Body);
        Assert.That(link.Success, Is.True, $"no activation link in the mail to {address}:{Environment.NewLine}{received[0].Body}");
        return Uri.UnescapeDataString(link.Groups["token"].Value);
    }

    public async ValueTask DisposeAsync()
    {
        api.Dispose();
        await container.DisposeAsync();
    }

    private static async Task<ReceivedMail> DecodeAsync(string raw, CancellationToken cancellationToken)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(raw));
        using var message = await MimeMessage.LoadAsync(stream, cancellationToken);
        return new ReceivedMail(
            message.To.Mailboxes.Select(mailbox => mailbox.Address).ToList(),
            message.Subject ?? string.Empty,
            message.TextBody ?? string.Empty);
    }
}
