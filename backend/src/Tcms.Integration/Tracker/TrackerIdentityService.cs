using Microsoft.EntityFrameworkCore;
using Npgsql;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using IdentityRow = Tcms.Integration.Persistence.TrackerIdentity;
using View = Tcms.Http.Contract.TrackerIdentity;

namespace Tcms.Integration.Tracker;

/// <summary>
/// One person's connections — the Java <c>TrackerIdentityService</c>. Row-level security isolates companies and not people, so
/// every read and write here filters <c>user_id</c> = the caller: this service is the whole of that boundary.
/// </summary>
internal sealed class TrackerIdentityService(
    TcmsDbContext db,
    TrackerAdapters adapters,
    TrackerCache cache,
    SecretCipher cipher,
    OutboundUrlGuard guard,
    ICompanyContext companyContext,
    TimeProvider time,
    IIdGenerator ids)
{
    private const string HostIndex = "tracker_identity_host_idx";

    public async Task<IReadOnlyList<View>> ListAsync(Guid userId, CancellationToken cancellationToken) =>
        (await db.Set<IdentityRow>().AsNoTracking()
            .Where(identity => identity.UserId == userId)
            .OrderBy(identity => identity.BaseUrl).ThenBy(identity => identity.Id)
            .ToListAsync(cancellationToken))
        .Select(ViewOf)
        .ToList();

    /// <summary>A second connection to the same host rotates the token.</summary>
    public async Task<TrackerIdentityWrite> ConnectAsync(
        Guid userId, TrackerIdentityBody body, CancellationToken cancellationToken)
    {
        var provider = TrackerProviders.Parse(body.Provider);
        var baseUrl = TrackerHost.Normalise(body.BaseUrl);
        var secret = body.Secret?.Trim() ?? string.Empty;
        var accountId = string.IsNullOrWhiteSpace(body.AccountId) ? null : body.AccountId.Trim();
        var errors = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        if (provider is null)
        {
            errors["provider"] = [TrackerProviders.Choose];
        }

        if (body.AuthMethod is { } method && method.Trim() != nameof(TrackerIdentityAuthMethod.PAT))
        {
            errors["authMethod"] = ["Only a personal access token is supported yet."];
        }

        if (secret.Length == 0)
        {
            errors["secret"] = ["Paste the token you created in the tracker."];
        }

        if (provider == TrackerProvider.JIRA_CLOUD && accountId is null)
        {
            errors["accountId"] = ["Jira Cloud needs the email address of the Atlassian account this token belongs to."];
        }

        if (await BaseUrlErrorAsync(baseUrl, cancellationToken) is { } refusedUrl)
        {
            errors["baseUrl"] = [refusedUrl];
        }

        if (provider is null || errors.Count > 0)
        {
            return new TrackerIdentityWrite.Invalid(errors);
        }

        var now = time.GetUtcNow();
        var providerName = provider.Value.ToString();
        var identity = await OfHostAsync(userId, providerName, baseUrl, cancellationToken);
        var created = identity is null;
        if (identity is null)
        {
            identity = IdentityRow.Connect(
                ids.NewId(),
                companyContext.CompanyId ?? throw new CompanyContextMissingException(),
                userId,
                providerName,
                baseUrl,
                cipher.Encrypt(secret),
                SecretHint.Of(secret),
                accountId,
                body.ExpiresAt,
                now);
            db.Add(identity);
        }
        else
        {
            identity.Rotate(cipher.Encrypt(secret), SecretHint.Of(secret), accountId, body.ExpiresAt, now);
        }

        if (!await TrySaveAsync(cancellationToken))
        {
            return new TrackerIdentityWrite.Stale();
        }

        cache.Forget(userId);
        return new TrackerIdentityWrite.Connected(ViewOf(identity), created);
    }

    public async Task<TrackerIdentityWrite> DisconnectAsync(Guid userId, Guid identityId, CancellationToken cancellationToken)
    {
        if (await OwnAsync(userId, identityId, cancellationToken) is not { } identity)
        {
            return new TrackerIdentityWrite.NotFound();
        }

        db.Remove(identity);
        if (!await TrySaveAsync(cancellationToken))
        {
            return new TrackerIdentityWrite.Stale();
        }

        cache.Forget(userId);
        return new TrackerIdentityWrite.Disconnected();
    }

    /// <summary>Asks the tracker whether the token still works, and remembers the answer.</summary>
    public async Task<TrackerIdentityWrite> TestAsync(Guid userId, Guid identityId, CancellationToken cancellationToken)
    {
        if (await OwnAsync(userId, identityId, cancellationToken) is not { } identity)
        {
            return new TrackerIdentityWrite.NotFound();
        }

        var credential = CredentialOf(identity);
        var now = time.GetUtcNow();
        string? error = null;
        try
        {
            await adapters.For(credential.Provider).VerifyAsync(credential, cancellationToken);
        }
        catch (TrackerUnavailableException refused)
        {
            error = SecretRedaction.Apply(refused.Message, credential.Secret);
        }

        identity.RecordCheck(error, now);
        if (!await TrySaveAsync(cancellationToken))
        {
            return new TrackerIdentityWrite.Stale();
        }

        cache.Forget(userId);
        return new TrackerIdentityWrite.Checked(new TrackerConnectionCheck(now, error, error is null));
    }

    /// <summary>The caller's own opened credential for a host, or null when they have no usable one.</summary>
    public async Task<TrackerCredential?> CredentialForAsync(
        Guid userId, string provider, string baseUrl, CancellationToken cancellationToken) =>
        await OfHostAsync(userId, provider, baseUrl, cancellationToken) is { Enabled: true } identity
            ? CredentialOf(identity)
            : null;

    /// <summary>
    /// Marks the caller's connection with what the tracker said, in the caller's transaction. One statement, so a token rotated
    /// while the call was out cannot make the answer to a refused filing a lost-update error.
    /// </summary>
    public async Task RecordFailureAsync(
        Guid userId, string provider, string baseUrl, string redactedMessage, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        await db.Set<IdentityRow>()
            .Where(identity => identity.UserId == userId && identity.Provider == provider && identity.BaseUrl == baseUrl)
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(identity => identity.LastError, redactedMessage)
                    .SetProperty(identity => identity.LastCheckedAt, now)
                    .SetProperty(identity => identity.UpdatedAt, now)
                    .SetProperty(identity => identity.LockVersion, identity => identity.LockVersion + 1),
                cancellationToken);
    }

    private static View ViewOf(IdentityRow identity) => new(
        identity.AccountId,
        ContractEnum.Parse<TrackerIdentityAuthMethod>(identity.AuthMethod),
        identity.BaseUrl,
        Instant.Of(identity.CreatedAt),
        identity.Enabled,
        Instant.Of(identity.ExpiresAt),
        identity.Id,
        Instant.Of(identity.LastCheckedAt),
        identity.LastError,
        ContractEnum.Parse<TrackerProvider>(identity.Provider),
        identity.SecretHint,
        Instant.Of(identity.UpdatedAt));

    private TrackerCredential CredentialOf(IdentityRow identity) => new(
        ContractEnum.Parse<TrackerProvider>(identity.Provider),
        identity.BaseUrl,
        identity.AccountId,
        cipher.Decrypt(identity.Secret));

    private Task<IdentityRow?> OwnAsync(Guid userId, Guid identityId, CancellationToken cancellationToken) =>
        db.Set<IdentityRow>()
            .FirstOrDefaultAsync(identity => identity.Id == identityId && identity.UserId == userId, cancellationToken);

    private Task<IdentityRow?> OfHostAsync(Guid userId, string provider, string baseUrl, CancellationToken cancellationToken) =>
        db.Set<IdentityRow>().FirstOrDefaultAsync(
            identity => identity.UserId == userId && identity.Provider == provider && identity.BaseUrl == baseUrl,
            cancellationToken);

    private async Task<string?> BaseUrlErrorAsync(string baseUrl, CancellationToken cancellationToken)
    {
        if (baseUrl.Length == 0)
        {
            return "Give the tracker's address.";
        }

        return await guard.CheckAsync(baseUrl, cancellationToken) switch
        {
            OutboundUrlGuard.Verdict.NotHttps =>
                "The address must start with https:// — a token sent in clear text is already spent.",
            OutboundUrlGuard.Verdict.Malformed => "That is not a valid address.",
            OutboundUrlGuard.Verdict.Unresolvable => "That address does not resolve to a server.",
            OutboundUrlGuard.Verdict.PrivateDestination => "This instance will not connect to a private address.",
            _ => null,
        };
    }

    private async Task<bool> TrySaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: HostIndex })
        {
            return false;
        }
    }
}
