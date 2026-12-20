using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Tcms.Http.Contract;
using Tcms.Identity;
using Tcms.Integration.Notifications;

namespace Tcms.Integration.UnitTests.Notifications;

/// <summary>The send itself, against a loopback socket that speaks just enough SMTP to accept one message.</summary>
public sealed class EmailRelayTests
{
    [Test]
    public async Task Should_HandTheRelayEveryRecipient_When_ARelayIsConfigured()
    {
        using var relay = new TcpListener(IPAddress.Loopback, 0);
        relay.Start();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var received = AcceptOneAsync(relay, deadline.Token);
        var adapter = new EmailNotificationAdapter(
            Options.Create(new MailOptions { Host = "127.0.0.1", Port = ((IPEndPoint)relay.LocalEndpoint).Port }),
            Options.Create(new NotificationMailOptions()),
            TimeProvider.System);

        await adapter.DeliverAsync(
            new("Done", "s", []), new(NotificationChannelKind.EMAIL, null, ["lead@acme.test", "ci@acme.test"]), deadline.Token);

        var commands = await received;
        Assert.That(
            commands.Where(line => line.StartsWith("MAIL", StringComparison.Ordinal) || line.StartsWith("RCPT", StringComparison.Ordinal)),
            Is.EqualTo(new[] { "MAIL FROM:<tcms@localhost>", "RCPT TO:<lead@acme.test>", "RCPT TO:<ci@acme.test>" }));
    }

    [Test]
    public async Task Should_LogIn_When_TheRelayHasCredentials()
    {
        using var relay = new TcpListener(IPAddress.Loopback, 0);
        relay.Start();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var received = AcceptOneAsync(relay, deadline.Token);
        var adapter = new EmailNotificationAdapter(
            Options.Create(new MailOptions
            {
                Host = "127.0.0.1",
                Port = ((IPEndPoint)relay.LocalEndpoint).Port,
                Username = "relay-user",
                Password = "relay-pass",
            }),
            Options.Create(new NotificationMailOptions()),
            TimeProvider.System);

        await adapter.DeliverAsync(new("Done", "s", []), new(NotificationChannelKind.EMAIL, null, ["a@b.test"]), deadline.Token);

        var commands = await received;
        Assert.That(
            commands.Where(line => line.StartsWith("AUTH", StringComparison.Ordinal) || line.StartsWith("MAIL", StringComparison.Ordinal)),
            Is.EqualTo(new[] { "AUTH PLAIN AHJlbGF5LXVzZXIAcmVsYXktcGFzcw==", "MAIL FROM:<tcms@localhost>" }),
            "logged in, then sent");
    }

    [Test]
    public async Task Should_GiveUp_When_TheRelayNeverGreets()
    {
        using var relay = new TcpListener(IPAddress.Loopback, 0);
        relay.Start();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var time = new FakeTimeProvider();
        var adapter = new EmailNotificationAdapter(
            Options.Create(new MailOptions { Host = "127.0.0.1", Port = ((IPEndPoint)relay.LocalEndpoint).Port }),
            Options.Create(new NotificationMailOptions()),
            time);

        async Task SendToASilentRelayAsync()
        {
            var delivery = adapter.DeliverAsync(
                new("Done", "s", []), new(NotificationChannelKind.EMAIL, null, ["a@b.test"]), deadline.Token);
            using var silent = await relay.AcceptTcpClientAsync(deadline.Token);
            time.Advance(TimeSpan.FromSeconds(11));
            await delivery;
        }

        Assert.CatchAsync<OperationCanceledException>(SendToASilentRelayAsync);
        Assert.That(deadline.IsCancellationRequested, Is.False, "the adapter's own deadline, not the test's");
    }

    private static async Task<List<string>> AcceptOneAsync(TcpListener relay, CancellationToken cancellationToken)
    {
        using var client = await relay.AcceptTcpClientAsync(cancellationToken);
        await using var stream = client.GetStream();
        using var reader = new StreamReader(stream);
        await using var writer = new StreamWriter(stream) { NewLine = "\r\n", AutoFlush = true };
        var commands = new List<string>();
        await writer.WriteLineAsync("220 relay");
        var inData = false;
        while (await reader.ReadLineAsync(cancellationToken) is { } line)
        {
            if (inData)
            {
                inData = line != ".";
                if (!inData)
                {
                    await writer.WriteLineAsync("250 queued");
                }

                continue;
            }

            commands.Add(line);
            inData = line == "DATA";
            await writer.WriteLineAsync(Reply(line));
            if (line == "QUIT")
            {
                break;
            }
        }

        return commands;
    }

    private static string Reply(string command) => command switch
    {
        "DATA" => "354 go",
        "QUIT" => "221 bye",
        _ when command.StartsWith("EHLO", StringComparison.Ordinal) => "250-relay\r\n250 AUTH PLAIN",
        _ when command.StartsWith("AUTH", StringComparison.Ordinal) => "235 2.7.0 accepted",
        _ => "250 ok",
    };
}
