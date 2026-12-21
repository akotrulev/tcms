using System.Diagnostics;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Net.Http.Headers;
using Tcms.Http.Telemetry;
using Tcms.Integration.Persistence;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using ProjectEntity = Tcms.Project.Persistence.Project;
using RepositoryEntity = Tcms.Project.Persistence.ProjectRepo;

namespace Tcms.Integration.GitHub;

/// <summary>
/// Takes one GitHub delivery (plan 038 B2). The request has no session and no company, so the hook id is looked up in the instance
/// scope and everything after runs in a child scope entered in the company that lookup names — never one a request says. Nothing of
/// the body is read before the signature has been checked over its raw bytes, in constant time. The order of refusals is
/// <c>404</c>, <c>413</c>, <c>415</c>, <c>401</c>, <c>400</c>. A <c>pull_request</c> change is recorded as
/// <c>integration.pull_request_changed</c> in the same save that stamps the connection, so a lost write fails the delivery and GitHub
/// shows it red; the tracker applies it from the outbox. No secret, hook id, title, branch or login reaches a span, metric or log line.
/// </summary>
internal sealed partial class GitHubDeliveryReceiver(
    ChildScopes scopes, SecretCipher cipher, TimeProvider time, ILogger<GitHubDeliveryReceiver> logger)
{
    public const int MaxBodyBytes = 5 * 1024 * 1024;

    private const string Ping = "ping";
    private const string PullRequestEvent = "pull_request";
    private const string JsonMediaType = "application/json";
    private const string Aggregate = "repository";
    private const int MaxFullName = 200;

    private static readonly HashSet<string> ActedOn = new(StringComparer.Ordinal)
    {
        "opened", "reopened", "edited", "ready_for_review", "converted_to_draft", "closed",
    };

    public async Task<DeliveryOutcome> ReceiveAsync(Guid hookId, DeliveryRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        using var activity = IntegrationTelemetry.Source.StartActivity(IntegrationTelemetry.GitHubDeliverySpan);
        try
        {
            var outcome = await ReceiveCoreAsync(hookId, request, cancellationToken);
            var name = Name(outcome);
            activity?.SetTag(IntegrationTelemetry.OutcomeTag, name);
            IntegrationTelemetry.GitHubDeliveries.Add(1, new KeyValuePair<string, object?>(IntegrationTelemetry.OutcomeTag, name));
            return outcome;
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            activity.Failed(failure);
            IntegrationTelemetry.GitHubDeliveries.Add(1, new KeyValuePair<string, object?>(IntegrationTelemetry.OutcomeTag, "failed"));
            throw;
        }
    }

    internal static string Name(DeliveryOutcome outcome) => outcome switch
    {
        DeliveryOutcome.Unknown => "unknown",
        DeliveryOutcome.TooLarge => "too_large",
        DeliveryOutcome.Unsupported => "unsupported",
        DeliveryOutcome.Refused => "refused",
        DeliveryOutcome.BadRequest => "bad_request",
        DeliveryOutcome.Ping => "ping",
        DeliveryOutcome.Queued => "queued",
        DeliveryOutcome.Ignored => "ignored",
        _ => throw new UnreachableException($"An unnamed delivery outcome: {outcome}."),
    };

    private async Task<DeliveryOutcome> ReceiveCoreAsync(Guid hookId, DeliveryRequest request, CancellationToken cancellationToken)
    {
        var company = await scopes.InInstanceAsync(services => services.GetRequiredService<TcmsDbContext>()
            .Set<GithubHookLookup>().AsNoTracking()
            .Where(lookup => lookup.HookId == hookId)
            .Select(lookup => (Guid?)lookup.CompanyId)
            .FirstOrDefaultAsync(cancellationToken));
        if (company is not { } companyId)
        {
            LogUnknown();
            return DeliveryOutcome.Unknown;
        }

        if (await ReadBodyAsync(request, cancellationToken) is not { } body)
        {
            LogRefusedRequest("the body is over the cap");
            return DeliveryOutcome.TooLarge;
        }

        if (!IsJson(request.ContentType))
        {
            LogRefusedRequest("the content type is not JSON");
            return DeliveryOutcome.Unsupported;
        }

        return await scopes.InCompanyAsync(
            companyId, services => ApplyAsync(services, hookId, request, body, cancellationToken));
    }

    private async Task<DeliveryOutcome> ApplyAsync(
        IServiceProvider services, Guid hookId, DeliveryRequest request, byte[] body, CancellationToken cancellationToken)
    {
        var db = services.GetRequiredService<TcmsDbContext>();
        if (await db.Set<GithubConnection>().FirstOrDefaultAsync(connection => connection.Id == hookId, cancellationToken)
            is not { } connection)
        {
            LogUnknown();
            return DeliveryOutcome.Unknown;
        }

        var now = time.GetUtcNow();
        if (!GitHubSignature.IsValid(cipher.Decrypt(connection.Secret), body, request.Signature))
        {
            connection.Refused(now);
            await db.SaveChangesAsync(cancellationToken);
            LogSignatureRefused(connection.ProjectId);
            return DeliveryOutcome.Refused;
        }

        if (request.Event == Ping)
        {
            return await AcknowledgeAsync(db, connection, body, now, cancellationToken);
        }

        if (request.Event != PullRequestEvent)
        {
            return await IgnoreAsync(db, connection, now, cancellationToken);
        }

        return await RecordAsync(services, db, connection, body, now, cancellationToken);
    }

    private async Task<DeliveryOutcome> AcknowledgeAsync(
        TcmsDbContext db, GithubConnection connection, byte[] body, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (Parse(body) is not { } document)
        {
            LogUnreadable(connection.ProjectId);
            return DeliveryOutcome.BadRequest;
        }

        using (document)
        {
            var name = PullRequestPayload.Member(document.RootElement, "repository") is { } repository
                ? PullRequestPayload.Text(repository, "full_name")
                : null;
            connection.Delivered(name is { Length: > 0 and <= MaxFullName } ? name : null, now);
        }

        await db.SaveChangesAsync(cancellationToken);
        LogPinged(connection.ProjectId);
        return DeliveryOutcome.Ping;
    }

    private async Task<DeliveryOutcome> IgnoreAsync(
        TcmsDbContext db, GithubConnection connection, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (await ProjectOfAsync(db, connection, cancellationToken) is not { ArchivedAt: null })
        {
            return DeliveryOutcome.Ignored;
        }

        connection.Delivered(null, now);
        await db.SaveChangesAsync(cancellationToken);
        return DeliveryOutcome.Ignored;
    }

    private async Task<DeliveryOutcome> RecordAsync(
        IServiceProvider services, TcmsDbContext db, GithubConnection connection, byte[] body, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (Parse(body) is not { } document)
        {
            LogUnreadable(connection.ProjectId);
            return DeliveryOutcome.BadRequest;
        }

        using (document)
        {
            var root = document.RootElement;
            if (PullRequestPayload.Text(root, "action") is not { } action)
            {
                LogUnreadable(connection.ProjectId);
                return DeliveryOutcome.BadRequest;
            }

            if (!ActedOn.Contains(action))
            {
                return await IgnoreAsync(db, connection, now, cancellationToken);
            }

            if (!PullRequestPayload.TryRead(root, action, out var pull) || pull is null)
            {
                LogUnreadable(connection.ProjectId);
                return DeliveryOutcome.BadRequest;
            }

            return await QueueAsync(services, db, connection, pull, now, cancellationToken);
        }
    }

    private async Task<DeliveryOutcome> QueueAsync(
        IServiceProvider services, TcmsDbContext db, GithubConnection connection, PullRequestPayload pull, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (await ProjectOfAsync(db, connection, cancellationToken) is not { ArchivedAt: null } project)
        {
            return DeliveryOutcome.Ignored;
        }

        var defaultBranch = await db.Set<RepositoryEntity>().AsNoTracking()
            .Where(repository => repository.Id == connection.RepositoryId)
            .Select(repository => repository.DefaultBranch)
            .FirstOrDefaultAsync(cancellationToken);
        if (defaultBranch is null)
        {
            LogUnknown();
            return DeliveryOutcome.Unknown;
        }

        services.GetRequiredService<IOutbox>().Record(
            Aggregate,
            connection.RepositoryId,
            OutboxEvents.PullRequestChanged,
            new PullRequestChanged(
                connection.ProjectId,
                connection.RepositoryId,
                pull.RepositoryFullName,
                pull.Number,
                pull.Url,
                pull.StoredTitle,
                pull.BaseBranch,
                string.Equals(pull.BaseBranch, defaultBranch, StringComparison.Ordinal),
                pull.FromFork,
                pull.AuthorLogin,
                pull.State,
                pull.UpdatedAt,
                PullRequestReferences.Of(project.Key, pull.Title, pull.HeadBranch, pull.Description)));
        connection.Delivered(pull.RepositoryFullName.Length <= MaxFullName ? pull.RepositoryFullName : null, now);
        await db.SaveChangesAsync(cancellationToken);
        LogQueued(connection.ProjectId);
        return DeliveryOutcome.Queued;
    }

    private static Task<ProjectRow?> ProjectOfAsync(TcmsDbContext db, GithubConnection connection, CancellationToken cancellationToken) =>
        db.Set<ProjectEntity>().AsNoTracking()
            .Where(project => project.Id == connection.ProjectId)
            .Select(project => new ProjectRow(project.Key, project.ArchivedAt))
            .FirstOrDefaultAsync(cancellationToken);

    private static JsonDocument? Parse(byte[] body)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(body);
        }
        catch (JsonException)
        {
            return null;
        }

        if (document.RootElement.ValueKind == JsonValueKind.Object)
        {
            return document;
        }

        document.Dispose();
        return null;
    }

    internal static bool IsJson(string? contentType) =>
        MediaTypeHeaderValue.TryParse(contentType, out var media)
        && media.MediaType.Equals(JsonMediaType, StringComparison.OrdinalIgnoreCase);

    /// <summary>The body, or null when it is over <see cref="MaxBodyBytes"/>; a declared length over the cap is refused unread.</summary>
    internal static async Task<byte[]?> ReadBodyAsync(DeliveryRequest request, CancellationToken cancellationToken)
    {
        if (request.ContentLength > MaxBodyBytes)
        {
            return null;
        }

        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await request.Body.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > MaxBodyBytes)
            {
                return null;
            }

            await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken);
        }

        return buffer.ToArray();
    }

    private sealed record ProjectRow(string Key, DateTime? ArchivedAt);

    [LoggerMessage(Level = LogLevel.Debug, Message = "A GitHub delivery named no connection")]
    private partial void LogUnknown();

    [LoggerMessage(Level = LogLevel.Information, Message = "A GitHub delivery was refused before it was read: {Reason}")]
    private partial void LogRefusedRequest(string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "A GitHub delivery for project {ProjectId} was refused: the signature did not match")]
    private partial void LogSignatureRefused(Guid projectId);

    [LoggerMessage(Level = LogLevel.Information, Message = "A signed GitHub delivery for project {ProjectId} could not be read")]
    private partial void LogUnreadable(Guid projectId);

    [LoggerMessage(Level = LogLevel.Information, Message = "GitHub's ping reached the connection of project {ProjectId}")]
    private partial void LogPinged(Guid projectId);

    [LoggerMessage(Level = LogLevel.Information, Message = "A pull request change for project {ProjectId} was recorded for the tracker")]
    private partial void LogQueued(Guid projectId);
}
