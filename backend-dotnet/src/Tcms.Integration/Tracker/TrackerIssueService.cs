using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Integration.Persistence;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using BindingRow = Tcms.Integration.Persistence.TrackerBinding;

namespace Tcms.Integration.Tracker;

/// <summary>
/// Search, preview and filing, each as the caller and with their credential — the Java <c>TrackerIssueService</c>. A read that
/// cannot be answered says which of three states it is in and never fails the page.
/// </summary>
internal sealed partial class TrackerIssueService(
    TcmsDbContext db,
    ProjectScope scope,
    TrackerIdentityService identities,
    TrackerAdapters adapters,
    TrackerCache cache,
    IOutbox outbox,
    ICompanyContext companyContext,
    TimeProvider time,
    IIdGenerator ids,
    ILogger<TrackerIssueService> logger)
{
    public const string CreateDefect = "defect:create";

    /// <summary>The longest <c>Idempotency-Key</c> stored, the contract's <c>maxLength</c>.</summary>
    public const int MaxIdempotencyKey = 200;

    private const int SearchLimit = 20;

    private const string IdempotencyIndex = "tracker_issue_creation_idempotency_idx";

    /// <summary>Null when the project cannot be reached.</summary>
    public async Task<TrackerIssueSearch?> SearchAsync(
        Guid userId, Guid projectId, string query, Guid? bindingId, CancellationToken cancellationToken)
    {
        if (!await scope.IsVisibleAsync(userId, projectId, cancellationToken))
        {
            return null;
        }

        if (await SelectAsync(projectId, bindingId, cancellationToken) is not { } binding)
        {
            return Unsearched(TrackerIssueAvailability.UNAVAILABLE);
        }

        if (await identities.CredentialForAsync(userId, binding.Provider, binding.BaseUrl, cancellationToken) is not { } credential)
        {
            return Unsearched(TrackerIssueAvailability.NOT_CONNECTED);
        }

        var target = TargetOf(binding);
        try
        {
            var issues = await adapters.For(target.Provider)
                .SearchAsync(credential, target, query, SearchLimit, cancellationToken);
            return new TrackerIssueSearch(issues, TrackerIssueAvailability.AVAILABLE);
        }
        catch (TrackerUnavailableException)
        {
            return Unsearched(TrackerIssueAvailability.UNAVAILABLE);
        }
    }

    /// <summary>Null when the project cannot be reached.</summary>
    public async Task<TrackerIssueLookup?> LookupAsync(
        Guid userId, Guid projectId, string issueId, Guid? bindingId, CancellationToken cancellationToken)
    {
        if (!await scope.IsVisibleAsync(userId, projectId, cancellationToken))
        {
            return null;
        }

        if (await SelectAsync(projectId, bindingId, cancellationToken) is not { } binding)
        {
            return new TrackerIssueLookup(null, TrackerIssueAvailability.UNAVAILABLE);
        }

        if (await identities.CredentialForAsync(userId, binding.Provider, binding.BaseUrl, cancellationToken) is not { } credential)
        {
            return new TrackerIssueLookup(null, TrackerIssueAvailability.NOT_CONNECTED);
        }

        var target = TargetOf(binding);
        try
        {
            var issue = await cache.GetAsync(
                userId,
                target.BindingId,
                issueId,
                token => adapters.For(target.Provider).GetAsync(credential, target, issueId, token),
                cancellationToken);
            return new TrackerIssueLookup(
                issue, issue is null ? TrackerIssueAvailability.UNAVAILABLE : TrackerIssueAvailability.AVAILABLE);
        }
        catch (TrackerUnavailableException)
        {
            return new TrackerIssueLookup(null, TrackerIssueAvailability.UNAVAILABLE);
        }
    }

    /// <summary>
    /// Files an issue once per <paramref name="idempotencyKey"/>. The attempt, the outcome and the event commit together. Once
    /// the attempt is written nothing is cancelled with the request: a caller who hangs up must not leave an issue in the
    /// tracker that nothing here records.
    /// </summary>
    public async Task<TrackerIssueWrite> FileAsync(
        Guid userId, Guid projectId, TrackerIssueBody body, string? idempotencyKey, CancellationToken cancellationToken)
    {
        using var span = IntegrationTelemetry.Source.StartActivity(IntegrationTelemetry.IssueCreateSpan);
        var companyId = companyContext.CompanyId ?? throw new CompanyContextMissingException();
        span?.SetTag(TelemetryAttributes.CompanyId, companyId)
            .SetTag(TelemetryAttributes.ProjectId, projectId)
            .SetTag(TelemetryAttributes.UserId, userId);

        switch (await scope.CheckAsync(userId, projectId, CreateDefect, cancellationToken))
        {
            case ProjectScope.Gate.Unreachable:
                return new TrackerIssueWrite.NotFound();
            case ProjectScope.Gate.Denied:
                return new TrackerIssueWrite.Forbidden();
        }

        if (Validate(body, idempotencyKey) is { } errors)
        {
            return new TrackerIssueWrite.Invalid(errors);
        }

        var title = body.Title?.Trim() ?? string.Empty;
        if (await ReplayOfAsync(projectId, userId, idempotencyKey, cancellationToken) is { } replay)
        {
            return replay;
        }

        if (await SelectAsync(projectId, body.BindingId, cancellationToken) is not { } binding)
        {
            return new TrackerIssueWrite.NotFound();
        }

        if (await identities.CredentialForAsync(userId, binding.Provider, binding.BaseUrl, cancellationToken) is not { } credential)
        {
            return new TrackerIssueWrite.NotConnected();
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var attempt = TrackerIssueCreation.Begin(
            ids.NewId(), companyId, projectId, binding.Id, userId, body.ExecutionId, binding.Provider, idempotencyKey,
            time.GetUtcNow());
        db.Add(attempt);
        try
        {
            // A second request with the same key waits here, on the index, until the first commits: it never reaches the tracker.
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: IdempotencyIndex })
        {
            await transaction.RollbackAsync(cancellationToken);
            db.ChangeTracker.Clear();
            if (await ReplayOfAsync(projectId, userId, idempotencyKey, cancellationToken) is not { } winner)
            {
                throw;
            }

            return winner;
        }

        var target = TargetOf(binding);
        TrackerIssue issue;
        try
        {
            issue = await adapters.For(target.Provider).CreateAsync(
                credential,
                target,
                new TrackerDraft(title, body.Description, target.Setting("issueType"), target.Setting("areaPath")),
                CancellationToken.None);
        }
        catch (TrackerUnavailableException refused)
        {
            var message = SecretRedaction.Apply(refused.Message, credential.Secret);
            attempt.Failed(message, time.GetUtcNow());
            await identities.RecordFailureAsync(userId, binding.Provider, binding.BaseUrl, message, CancellationToken.None);
            await db.SaveChangesAsync(CancellationToken.None);
            await transaction.CommitAsync(CancellationToken.None);
            LogNotFiled(binding.Provider, projectId);
            return new TrackerIssueWrite.Unavailable(message);
        }

        attempt.Succeeded(issue.Id, issue.Key, issue.Url, time.GetUtcNow());
        outbox.Record(
            "tracker_issue",
            attempt.Id,
            OutboxEvents.TrackerIssueCreated,
            new TrackerIssueCreatedEvent(
                ids.NewId(), companyId, projectId, body.ExecutionId, binding.Id, binding.Provider, issue.Id, issue.Key,
                issue.Url, userId));
        await db.SaveChangesAsync(CancellationToken.None);
        await transaction.CommitAsync(CancellationToken.None);
        LogFiled(binding.Provider, projectId);
        return new TrackerIssueWrite.Filed(
            new TrackerIssueCreatedView(target.Provider, issue.Id, issue.Key, issue.Url, binding.Id), true);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Tracker issue filed with {Provider} for project {ProjectId}")]
    private partial void LogFiled(string provider, Guid projectId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Provider} did not accept a filing for project {ProjectId}")]
    private partial void LogNotFiled(string provider, Guid projectId);

    private static Dictionary<string, IReadOnlyList<string>>? Validate(TrackerIssueBody body, string? idempotencyKey)
    {
        var errors = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(body.Title))
        {
            errors["title"] = ["Give the issue a title."];
        }

        if (idempotencyKey?.Length > MaxIdempotencyKey)
        {
            errors["Idempotency-Key"] = [$"The key must be at most {MaxIdempotencyKey} characters."];
        }

        return errors.Count > 0 ? errors : null;
    }

    private static TrackerIssueSearch Unsearched(TrackerIssueAvailability state) => new([], state);

    private static TrackerBindingTarget TargetOf(BindingRow binding) => new(
        binding.Id,
        ContractEnum.Parse<TrackerProvider>(binding.Provider),
        binding.BaseUrl,
        binding.ExternalProject,
        BindingConfig.Read(binding.Config));

    /// <summary>The named binding of this project, or its default; a disabled one is as if it were not there.</summary>
    private Task<BindingRow?> SelectAsync(Guid projectId, Guid? bindingId, CancellationToken cancellationToken)
    {
        var bindings = db.Set<BindingRow>().AsNoTracking()
            .Where(binding => binding.ProjectId == projectId && binding.Enabled);
        return bindingId is { } named
            ? bindings.FirstOrDefaultAsync(binding => binding.Id == named, cancellationToken)
            : bindings.FirstOrDefaultAsync(binding => binding.IsDefault, cancellationToken);
    }

    private async Task<TrackerIssueWrite?> ReplayOfAsync(
        Guid projectId, Guid userId, string? idempotencyKey, CancellationToken cancellationToken)
    {
        if (idempotencyKey is null)
        {
            return null;
        }

        var done = await db.Set<TrackerIssueCreation>().AsNoTracking().FirstOrDefaultAsync(
            creation => creation.ProjectId == projectId && creation.UserId == userId
                && creation.IdempotencyKey == idempotencyKey && creation.Status == TrackerIssueCreation.Created,
            cancellationToken);
        return done is null
            ? null
            : new TrackerIssueWrite.Filed(
                new TrackerIssueCreatedView(
                    ContractEnum.Parse<TrackerProvider>(done.Provider),
                    done.ExternalId ?? string.Empty,
                    done.ExternalKey ?? string.Empty,
                    done.Url ?? string.Empty,
                    done.BindingId),
                false);
    }
}
