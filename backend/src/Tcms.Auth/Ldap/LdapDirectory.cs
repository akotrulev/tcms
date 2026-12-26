using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Novell.Directory.Ldap;
using Tcms.Tenancy.Persistence;

namespace Tcms.Auth.Ldap;

/// <summary>
/// Search-then-bind against a customer's directory — the Java <c>LdapDirectory</c>, over the managed Novell client
/// (plan 026 D31: System.DirectoryServices.Protocols on macOS cannot be told to trust a configured CA).
/// </summary>
/// <remarks>
/// <para>The service account finds the entry; the person's own bind proves the password. The filter value is RFC 4515
/// escaped; more than one match is a refusal (an ambiguous filter would let one person sign in as whoever sorts first); a
/// referral is never followed — it is a server the <em>response</em> chose, and following it would bind there.</para>
/// <para><b>Every failure is the same null</b>, and nothing about the credential — identifier, DN, password — reaches a
/// log. A miss costs a bind too, so a stopwatch cannot tell "no such person" from "wrong password".</para>
/// </remarks>
internal sealed partial class LdapDirectory : IDisposable
{
    private const int AmbiguityLimit = 2;
    private const int DefaultLdapPort = 389;
    private const int DefaultLdapsPort = 636;

    private readonly IOptions<LdapOptions> options;
    private readonly ILogger<LdapDirectory> logger;
    private readonly X509Certificate2Collection trustedRoots = [];

    public LdapDirectory(IOptions<LdapOptions> options, ILogger<LdapDirectory> logger)
    {
        ArgumentNullException.ThrowIfNull(options);
        this.options = options;
        this.logger = logger;
        if (!string.IsNullOrWhiteSpace(options.Value.TrustedCaFile))
        {
            trustedRoots.ImportFromPemFile(options.Value.TrustedCaFile);
        }
    }

    public async Task<LdapEntry?> AuthenticateAsync(LdapTarget target, string identifier, string? password, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (string.IsNullOrEmpty(password))
        {
            return null;
        }

        using var bounded = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        bounded.CancelAfter(options.Value.ReadTimeout + options.Value.ConnectTimeout);
        try
        {
            var entry = await FindAsync(target, identifier, bounded.Token);
            var boundAs = entry?.Dn ?? $"uid={Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16))},{target.UserSearchBase}";
            var proven = await BindsAsync(target, boundAs, password, bounded.Token);
            return entry is not null && proven ? entry : null;
        }
        catch (Exception failure) when (IsDirectoryFailure(failure, cancellationToken))
        {
            LogUnresolved(logger, target.Url, failure.GetType().Name);
            return null;
        }
    }

    public void Dispose()
    {
        foreach (var root in trustedRoots)
        {
            root.Dispose();
        }
    }

    private async Task<LdapEntry?> FindAsync(LdapTarget target, string identifier, CancellationToken cancellationToken)
    {
        using var connection = await ConnectAsync(target, cancellationToken);
        if (!string.IsNullOrWhiteSpace(target.BindDn))
        {
            await connection.BindAsync(target.BindDn, target.BindPassword ?? string.Empty, cancellationToken);
        }

        var attributes = new[] { target.UserIdAttribute, target.EmailAttribute, target.DisplayNameAttribute }
            .OfType<string>()
            .ToArray();
        var constraints = new LdapSearchConstraints
        {
            MaxResults = AmbiguityLimit,
            ReferralFollowing = false,
            TimeLimit = (int)options.Value.ReadTimeout.TotalMilliseconds,
        };
        var results = await connection.SearchAsync(
            target.UserSearchBase, LdapConnection.ScopeSub, LdapValues.FilterFor(target.UserSearchFilter, identifier), attributes,
            false, constraints, cancellationToken);
        var matches = new List<LdapEntry?>();
        while (matches.Count < AmbiguityLimit && await results.HasMoreAsync(cancellationToken))
        {
            matches.Add(EntryOf(await results.NextAsync(cancellationToken), target));
        }

        return matches.Count == 1 ? matches[0] : null;
    }

    private async Task<bool> BindsAsync(LdapTarget target, string dn, string password, CancellationToken cancellationToken)
    {
        using var connection = await ConnectAsync(target, cancellationToken);
        try
        {
            await connection.BindAsync(dn, password, cancellationToken);
            return connection.Bound;
        }
        catch (LdapException)
        {
            return false;
        }
    }

    private async Task<LdapConnection> ConnectAsync(LdapTarget target, CancellationToken cancellationToken)
    {
        await RequestConnection.ReleaseAsync();
        var url = new Uri(target.Url);
        var secure = string.Equals(url.Scheme, "ldaps", StringComparison.OrdinalIgnoreCase);
        var connectionOptions = new LdapConnectionOptions().ConfigureRemoteCertificateValidationCallback(Trusts);
        if (secure)
        {
            connectionOptions.UseSsl();
        }

        var connection = new LdapConnection(connectionOptions)
        {
            ConnectionTimeout = (int)options.Value.ConnectTimeout.TotalMilliseconds,
        };
        try
        {
            await connection.ConnectAsync(url.Host, url.IsDefaultPort || url.Port < 0 ? (secure ? DefaultLdapsPort : DefaultLdapPort) : url.Port, cancellationToken);
            if (!secure && target.StartTls)
            {
                await connection.StartTlsAsync(cancellationToken);
            }

            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    /// <summary>
    /// The system's verdict stands unless the only fault is an unknown root, in which case the chain is rebuilt against
    /// <see cref="LdapOptions.TrustedCaFile"/> alone. A name mismatch is never forgiven: a certificate for another host
    /// proves nothing about this one.
    /// </summary>
    private bool Trusts(object sender, X509Certificate? certificate, X509Chain? chain, SslPolicyErrors errors)
    {
        if (errors == SslPolicyErrors.None)
        {
            return true;
        }

        if (errors != SslPolicyErrors.RemoteCertificateChainErrors || certificate is null || trustedRoots.Count == 0)
        {
            return false;
        }

        using var custom = new X509Chain();
        custom.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
        custom.ChainPolicy.CustomTrustStore.AddRange(trustedRoots);
        custom.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        foreach (var element in chain?.ChainElements ?? Enumerable.Empty<X509ChainElement>())
        {
            custom.ChainPolicy.ExtraStore.Add(element.Certificate);
        }

        using var leaf = new X509Certificate2(certificate);
        return custom.Build(leaf);
    }

    private static LdapEntry? EntryOf(Novell.Directory.Ldap.LdapEntry found, LdapTarget target)
    {
        var subject = LdapValues.SubjectOf(target.UserIdAttribute, BytesOf(found, target.UserIdAttribute));
        return subject is null
            ? null
            : new LdapEntry(found.Dn, subject, TextOf(found, target.EmailAttribute), TextOf(found, target.DisplayNameAttribute));
    }

    private static byte[]? BytesOf(Novell.Directory.Ldap.LdapEntry found, string attribute) =>
        found.GetAttributeSet().TryGetValue(attribute, out var value) ? value.ByteValue : null;

    private static string? TextOf(Novell.Directory.Ldap.LdapEntry found, string? attribute) =>
        attribute is not null && found.GetAttributeSet().TryGetValue(attribute, out var value) ? value.StringValue : null;

    private static bool IsDirectoryFailure(Exception failure, CancellationToken cancellationToken) =>
        failure switch
        {
            OperationCanceledException => !cancellationToken.IsCancellationRequested,
            LdapException or IOException or UriFormatException or InvalidOperationException
                or System.Net.Sockets.SocketException or System.Security.Authentication.AuthenticationException => true,
            _ => false,
        };

    [LoggerMessage(Level = LogLevel.Information, Message = "Directory lookup at {Url} did not resolve: {Failure}")]
    private static partial void LogUnresolved(ILogger logger, string url, string failure);
}
