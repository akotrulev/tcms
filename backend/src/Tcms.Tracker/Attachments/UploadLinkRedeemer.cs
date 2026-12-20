using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Tcms.Http;
using Tcms.Http.Telemetry;
using Tcms.Storage;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Persistence;

namespace Tcms.Tracker.Attachments;

/// <summary>
/// The one anonymous write: the link is the credential. The company comes from the digest's lookup row and from nothing the
/// request says, and every read and write runs in a child scope entered in it, so a session sent along is not consulted.
/// Nothing of the body is read until the link has proved good, and no connection is held while the file arrives.
/// </summary>
internal sealed partial class UploadLinkRedeemer(
    ChildScopes scopes,
    IAttachmentStore store,
    IIdGenerator ids,
    IOptions<StorageOptions> limits,
    ILogger<UploadLinkRedeemer> logger)
{
    private const string NameHeader = "X-Filename";
    private const string BodyField = "file";

    public async Task<LinkRedemption> RedeemAsync(string secret, SentFile sent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(sent);
        using var activity = TrackerTelemetry.Source.StartActivity(TrackerTelemetry.UploadLinkRedeemSpan);
        try
        {
            var redemption = await TakeAsync(secret, sent, cancellationToken);
            Report(activity, redemption);
            return redemption;
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            activity.Failed(failure);
            throw;
        }
    }

    /// <summary>The last path segment of the decoded name; null when there is none to speak of, or it holds a control character.</summary>
    internal static string? NameOf(string? encoded)
    {
        if (string.IsNullOrWhiteSpace(encoded))
        {
            return null;
        }

        var decoded = Uri.UnescapeDataString(encoded);
        return decoded.Any(char.IsControl) ? null : BlobUpload.SanitizeFilename(decoded);
    }

    private async Task<LinkRedemption> TakeAsync(string secret, SentFile sent, CancellationToken cancellationToken)
    {
        if (await LookUpAsync(secret, cancellationToken) is not { } lookup)
        {
            return new LinkRedemption.Unknown();
        }

        var checkedLink = await InCompanyAsync(
            lookup.CompanyId, links => links.CheckAsync(lookup.LinkId, cancellationToken));
        if (checkedLink is not LinkRedemption.Open open)
        {
            return checkedLink;
        }

        if (NameOf(sent.EncodedName) is not { } name)
        {
            return Invalid(NameHeader, "Name the file in the X-Filename header, percent-encoded.");
        }

        if (RefusalOfSize(sent.DeclaredLength) is { } declared)
        {
            return declared;
        }

        var storageKey = BlobUpload.Key(open.Link.CompanyId, open.Link.CreatedBy, ids);
        using var staged = await store.PutStreamAsync(storageKey, sent.Content, cancellationToken);
        if (RefusalOfSize(staged.Written.SizeBytes) is { } written)
        {
            return written;
        }

        var upload = new BlobUpload(name, UploadEndpoints.TypeOf(sent.ContentType), staged.Written.SizeBytes, sent.Content);
        return await InCompanyAsync(
            lookup.CompanyId, links => links.StoreAsync(open.Link, storageKey, upload, staged, cancellationToken));
    }

    /// <summary>A null size is one not yet known, and is judged once the bytes are in.</summary>
    private LinkRedemption? RefusalOfSize(long? bytes) => bytes switch
    {
        0 => Invalid(BodyField, "The body is empty. Send the file as the body."),
        { } size when size > limits.Value.MaxFileBytes => new LinkRedemption.TooLarge(),
        _ => null,
    };

    private async Task<UploadLinkLookup?> LookUpAsync(string secret, CancellationToken cancellationToken)
    {
        if (!UploadLinkSecret.IsShaped(secret))
        {
            return null;
        }

        var digest = UploadLinkSecret.Digest(secret);
        return await scopes.InInstanceAsync(services => services.GetRequiredService<TcmsDbContext>()
            .Set<UploadLinkLookup>().AsNoTracking()
            .SingleOrDefaultAsync(row => row.TokenHash == digest, cancellationToken));
    }

    private Task<LinkRedemption> InCompanyAsync(Guid companyId, Func<UploadLinkService, Task<LinkRedemption>> step) =>
        scopes.InCompanyAsync(companyId, services => step(services.GetRequiredService<UploadLinkService>()));

    private static LinkRedemption.Invalid Invalid(string field, string sentence) =>
        new(FieldErrors.One(field, sentence));

    private void Report(Activity? activity, LinkRedemption redemption)
    {
        var outcome = redemption switch
        {
            LinkRedemption.Stored => "stored",
            LinkRedemption.Expired => "expired",
            LinkRedemption.Forbidden => "forbidden",
            LinkRedemption.Invalid => "invalid",
            LinkRedemption.TooLarge => "too_large",
            _ => "unknown",
        };
        activity?.SetTag(TelemetryAttributes.Outcome, outcome);
        TrackerTelemetry.UploadLinksRedeemed.Add(1, new KeyValuePair<string, object?>(TelemetryAttributes.Outcome, outcome));
        if (redemption is not LinkRedemption.Stored)
        {
            LogRefused(outcome);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "A send to an upload link was refused: {Outcome}")]
    private partial void LogRefused(string outcome);
}
