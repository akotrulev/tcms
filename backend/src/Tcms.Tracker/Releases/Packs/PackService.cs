using System.Diagnostics;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Identity;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Issues;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using ProjectEntity = Tcms.Project.Persistence.Project;
using ReleaseAreaRow = Tcms.Tracker.Persistence.ReleaseArea;
using ReleasePackEntryRow = Tcms.Tracker.Persistence.ReleasePackEntry;
using ReleaseRow = Tcms.Tracker.Persistence.Release;
using StackRow = Tcms.Tracker.Persistence.Stack;

namespace Tcms.Tracker.Releases.Packs;

/// <summary>
/// A cut release's sheets (plan 044): the reads, the prompt, the two writes and the request for writing. All cost
/// <c>project:contribute</c>; the tester note also takes a signed-in person, because another person's assistant follows it, and so
/// does the request, whose jobs run on the asker's account.
/// </summary>
/// <remarks>
/// An entry's save share-locks the release, so no step of the release overtakes it while saves of different entries run
/// side by side; two saves of one entry are told apart by its version and its unique key. The note locks the release as
/// the other writes of a release area do, because it may add the area's row, and a request for writing does so that its
/// marks are not written over by a save.
/// </remarks>
internal sealed partial class PackService(
    TcmsDbContext db,
    ProjectScope scope,
    IProjectAccess access,
    PackReader reader,
    PackMaterialReader materials,
    PackWriteRequests writes,
    TrackerAudit audit,
    AfterCommit afterCommit,
    ITokenContext token,
    ICompanyContext companyContext,
    IIdGenerator ids,
    TimeProvider time,
    IOptions<InvitationOptions> web,
    ILogger<PackService> logger)
{
    private const string Contribute = "project:contribute";
    private const string UniqueEntry = "uq_release_pack_entry";
    private const string EntryOperation = "entry";
    private const string NoteOperation = "note";
    private const string WriteOperation = "write";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    private bool ByPerson => token.Token is null;

    public Task<TrackerGate<PackOutcome>> PackAsync(
        Guid userId, Guid releaseId, Guid? areaId, int part, CancellationToken cancellationToken) =>
        ReadPartAsync(
            userId, releaseId, areaId, part,
            async (_, release, found) => new PackOutcome.Read(await reader.PackAsync(release, found, cancellationToken)),
            cancellationToken);

    public Task<TrackerGate<PackOutcome>> MaterialAsync(
        Guid userId, Guid releaseId, Guid? areaId, int part, CancellationToken cancellationToken) =>
        ReadPartAsync(
            userId, releaseId, areaId, part,
            async (_, release, found) => new PackOutcome.Material(await materials.ReadAsync(release, found, cancellationToken)),
            cancellationToken);

    public Task<TrackerGate<PackOutcome>> PromptAsync(
        Guid userId, Guid releaseId, Guid? areaId, int part, CancellationToken cancellationToken) =>
        ReadPartAsync(
            userId, releaseId, areaId, part,
            async (project, release, found) =>
                new PackOutcome.Prompt(await BuildPromptAsync(project, release, found, cancellationToken)),
            cancellationToken);

    public Task<TrackerGate<PackOutcome>> SaveAsync(
        Guid userId, Guid releaseId, string key, PackEntryBody? body, CancellationToken cancellationToken) =>
        OnReleaseAsync(
            userId, releaseId, personOnly: false,
            (project, found) => TracedAsync(
                TrackerTelemetry.PackSaveSpan, userId, project.Id, found.Id, EntryOperation,
                () => PackRules.TryReadEntry(body, out var content, out var refused)
                    ? SaveEntryAsync(userId, project, found.Id, key, content, cancellationToken)
                    : Task.FromResult<PackOutcome>(new PackOutcome.Invalid(refused))),
            cancellationToken);

    public Task<TrackerGate<PackOutcome>> NoteAsync(
        Guid userId, Guid releaseId, PackNoteBody? body, CancellationToken cancellationToken) =>
        OnReleaseAsync(
            userId, releaseId, personOnly: true,
            (project, found) => TracedAsync(
                TrackerTelemetry.PackSaveSpan, userId, project.Id, found.Id, NoteOperation,
                () => PackRules.TryReadNote(body, out var content, out var refused)
                    ? SaveNoteAsync(userId, project, found.Id, content, cancellationToken)
                    : Task.FromResult<PackOutcome>(new PackOutcome.Invalid(refused))),
            cancellationToken);

    public Task<TrackerGate<PackOutcome>> RequestWriteAsync(
        Guid userId, Guid releaseId, PackWriteBody? body, CancellationToken cancellationToken) =>
        OnReleaseAsync(
            userId, releaseId, personOnly: true,
            (project, found) => TracedAsync(
                TrackerTelemetry.PackSaveSpan, userId, project.Id, found.Id, WriteOperation,
                () => PackWriteRules.TryRead(body, out var ask, out var refused)
                    ? AskAsync(userId, project.Id, found.Id, ask, cancellationToken)
                    : Task.FromResult<PackOutcome>(new PackOutcome.Invalid(refused))),
            cancellationToken);

    /// <summary>The release is in a state that has sheets, then the part is there.</summary>
    private Task<TrackerGate<PackOutcome>> ReadPartAsync(
        Guid userId,
        Guid releaseId,
        Guid? areaId,
        int part,
        Func<ProjectEntity, ReleaseRow, PackPart, Task<PackOutcome>> read,
        CancellationToken cancellationToken) =>
        OnReleaseAsync(
            userId, releaseId, personOnly: false,
            (project, release) => TracedAsync(
                TrackerTelemetry.PackReadSpan, userId, project.Id, release.Id, operation: null,
                async () =>
                {
                    if (PackRules.ReadRefusal(Enum.Parse<ReleaseStatus>(release.Status)) is { } refused)
                    {
                        return refused;
                    }

                    return await reader.PartAsync(release, areaId, part, cancellationToken) is { } found
                        ? await read(project, release, found)
                        : new PackOutcome.NotFound();
                }),
            cancellationToken);

    /// <summary>
    /// Reach, then the person where one is asked for, then the key: a CI credential holds no <c>project:contribute</c>, and
    /// what it is told of a note is that only a person sets one.
    /// </summary>
    private async Task<TrackerGate<PackOutcome>> OnReleaseAsync(
        Guid userId,
        Guid releaseId,
        bool personOnly,
        Func<ProjectEntity, ReleaseRow, Task<PackOutcome>> work,
        CancellationToken cancellationToken)
    {
        if (await db.Set<ReleaseRow>().AsNoTracking()
                .SingleOrDefaultAsync(release => release.Id == releaseId, cancellationToken) is not { } found
            || await scope.VisibleAsync(userId, found.ProjectId, cancellationToken) is not { } project)
        {
            return new TrackerGate<PackOutcome>.Unreachable();
        }

        if (personOnly && !ByPerson)
        {
            return new TrackerGate<PackOutcome>.Allowed(new PackOutcome.PersonRequired());
        }

        return await access.CanDoAsync(userId, project.Id, Contribute, cancellationToken)
            ? new TrackerGate<PackOutcome>.Allowed(await work(project, found))
            : new TrackerGate<PackOutcome>.Denied();
    }

    private async Task<PackOutcome> TracedAsync(
        string span, Guid userId, Guid projectId, Guid releaseId, string? operation, Func<Task<PackOutcome>> work)
    {
        using var activity = TrackerTelemetry.Source.StartActivity(span);
        activity?.SetTag(TelemetryAttributes.CompanyId, CompanyId);
        activity?.SetTag(TelemetryAttributes.ProjectId, projectId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        activity?.SetTag(TrackerTelemetry.ReleaseTag, releaseId);
        if (operation is not null)
        {
            activity?.SetTag(TrackerTelemetry.OperationTag, operation);
        }

        try
        {
            var outcome = await work();
            activity?.SetTag(TelemetryAttributes.Outcome, outcome.Name);
            return outcome;
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            activity.Failed(failure);
            throw;
        }
    }

    /// <summary>
    /// The address is <c>Tcms:Invitation:BaseUrl</c>, the web app's configured public one, and never the request's.
    /// </summary>
    private async Task<PackPrompt> BuildPromptAsync(
        ProjectEntity project, ReleaseRow release, PackPart part, CancellationToken cancellationToken)
    {
        var procedure = await db.Set<StackRow>().AsNoTracking()
            .Where(stack => stack.Id == release.StackId)
            .Select(stack => stack.TestProcedure)
            .SingleAsync(cancellationToken);
        var pack = await reader.PackAsync(release, part, cancellationToken);
        var soFar = await reader.SoFarAsync(release, part, cancellationToken);
        return new PackPrompt(PackPromptBuilder.Build(
            new PackPromptData(web.Value.BaseUrl, project.Id, project.Name, procedure, pack, soFar)));
    }

    private async Task<PackOutcome> SaveEntryAsync(
        Guid userId,
        ProjectEntity project,
        Guid releaseId,
        string key,
        EntryContent content,
        CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlAsync($"SELECT id FROM release WHERE id = {releaseId} FOR SHARE", cancellationToken);
        if (await db.Set<ReleaseRow>().AsNoTracking()
                .SingleOrDefaultAsync(row => row.Id == releaseId, cancellationToken) is not { } release)
        {
            return new PackOutcome.NotFound();
        }

        if (PackRules.WriteRefusal(Enum.Parse<ReleaseStatus>(release.Status), release.Version) is { } frozen)
        {
            return frozen;
        }

        if (await db.LiveByKeyAsync(key, cancellationToken) is not { } issue || issue.ProjectId != release.ProjectId)
        {
            return new PackOutcome.NotFound();
        }

        if (!(await db.InReleaseIdsAsync(release, cancellationToken)).Contains(issue.Id))
        {
            return new PackOutcome.NotAReleaseIssue();
        }

        var entry = await db.Set<ReleasePackEntryRow>()
            .SingleOrDefaultAsync(row => row.ReleaseId == release.Id && row.IssueId == issue.Id, cancellationToken);
        var decision = PackRules.Decide(
            ByPerson, entry?.EditedById is not null, entry?.RedraftRequestedAt is not null, entry?.LockVersion,
            content.LockVersion);
        if (decision is EntryDecision.Held or EntryDecision.Changed)
        {
            return decision == EntryDecision.Held ? new PackOutcome.EntryHeld() : new PackOutcome.EntryChanged();
        }

        var version = content.MaterialVersion ?? await CurrentVersionAsync(issue, cancellationToken);
        Write(entry, release, issue, content, version, userId, decision == EntryDecision.SaveHeld);
        audit.Record(
            project.Id, userId, "release.pack_entry_saved", "release", release.Id, Changes(issue, release), time.GetUtcNow());
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new PackOutcome.EntryChanged();
        }
        catch (DbUpdateException race) when (race.InnerException is PostgresException { ConstraintName: UniqueEntry })
        {
            return new PackOutcome.EntryChanged();
        }

        var saved = await SavedAsync(release, issue, cancellationToken);
        await CountAfterCommitAsync(issue.Id, release.Id, project.Id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new PackOutcome.Saved(saved);
    }

    private async Task<string> CurrentVersionAsync(IssueRow issue, CancellationToken cancellationToken) =>
        (await materials.SourcesAsync([issue], cancellationToken))[issue.Id].Version();

    private void Write(
        ReleasePackEntryRow? entry,
        ReleaseRow release,
        IssueRow issue,
        EntryContent content,
        string version,
        Guid userId,
        bool hold)
    {
        var questions = QuestionsColumn.ToJson(content.Questions);
        var now = time.GetUtcNow();
        if (entry is null)
        {
            db.Add(ReleasePackEntryRow.Write(
                ids.NewId(), CompanyId, release.ProjectId, release.Id, issue.Id, content.Body, questions, content.EvidenceOnly,
                content.NoScreen, version, userId, hold, now));
        }
        else
        {
            entry.Rewrite(content.Body, questions, content.EvidenceOnly, content.NoScreen, version, userId, hold, now);
        }
    }

    /// <summary>The saved issue as the pack shows it.</summary>
    private async Task<PackIssue> SavedAsync(ReleaseRow release, IssueRow issue, CancellationToken cancellationToken)
    {
        var listed = await reader.ReadListedAsync(release, issue.IssueKey, cancellationToken);
        return (await reader.IssuesAsync(release, [listed], cancellationToken))[0];
    }

    private JsonObject Changes(IssueRow issue, ReleaseRow release) => new()
    {
        ["key"] = issue.IssueKey,
        ["releaseId"] = release.Id,
        ["version"] = release.Version,
        ["writer"] = Writer(),
    };

    private string Writer() => ByPerson ? TrackerTelemetry.PersonWriter : TrackerTelemetry.TokenWriter;

    private Task CountAfterCommitAsync(Guid issueId, Guid releaseId, Guid projectId, CancellationToken cancellationToken)
    {
        var writer = Writer();
        return afterCommit.RunAsync(
            db,
            _ =>
            {
                TrackerTelemetry.PackEntries.Add(1, new KeyValuePair<string, object?>(TrackerTelemetry.WriterTag, writer));
                LogSaved(issueId, releaseId, projectId, writer);
                return Task.CompletedTask;
            },
            cancellationToken);
    }

    private async Task<PackOutcome> SaveNoteAsync(
        Guid userId, ProjectEntity project, Guid releaseId, NoteContent content, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlAsync($"SELECT id FROM release WHERE id = {releaseId} FOR NO KEY UPDATE", cancellationToken);
        if (await db.Set<ReleaseRow>().AsNoTracking()
                .SingleOrDefaultAsync(row => row.Id == releaseId, cancellationToken) is not { } release)
        {
            return new PackOutcome.NotFound();
        }

        if (PackRules.WriteRefusal(Enum.Parse<ReleaseStatus>(release.Status), release.Version) is { } frozen)
        {
            return frozen;
        }

        if (await reader.PartAsync(release, content.AreaId, content.Part, cancellationToken) is not { } part)
        {
            return new PackOutcome.NotFound();
        }

        var now = time.GetUtcNow();
        var number = (short)content.Part;
        var area = await db.Set<ReleaseAreaRow>().SingleOrDefaultAsync(
            row => row.ReleaseId == release.Id && row.AreaId == content.AreaId && row.Part == number, cancellationToken);
        if (area is null)
        {
            area = ReleaseAreaRow.Create(ids.NewId(), CompanyId, release.Id, content.AreaId, number, null, userId, now);
            db.Add(area);
        }

        area.Annotate(content.Note, userId, now);
        audit.Record(project.Id, userId, "release.pack_note_set", "release", release.Id, Changes(content, release), now);
        await db.SaveChangesAsync(cancellationToken);
        var pack = await reader.PackAsync(release, part, cancellationToken);
        await afterCommit.RunAsync(
            db,
            _ =>
            {
                LogNoteSet(release.Id, project.Id, content.Part, content.Note is null);
                return Task.CompletedTask;
            },
            cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new PackOutcome.Read(pack);
    }

    private async Task<PackOutcome> AskAsync(
        Guid userId, Guid projectId, Guid releaseId, PackWriteAsk ask, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlAsync($"SELECT id FROM release WHERE id = {releaseId} FOR NO KEY UPDATE", cancellationToken);
        if (await db.Set<ReleaseRow>().AsNoTracking()
                .SingleOrDefaultAsync(row => row.Id == releaseId, cancellationToken) is not { } release)
        {
            return new PackOutcome.NotFound();
        }

        if (PackRules.WriteRefusal(Enum.Parse<ReleaseStatus>(release.Status), release.Version) is { } frozen)
        {
            return frozen;
        }

        var outcome = await writes.AskAsync(userId, release, ask, cancellationToken);
        if (outcome is PackOutcome.Asked asked)
        {
            await transaction.CommitAsync(cancellationToken);
            LogAsked(releaseId, projectId, asked.Result.Parts.Count);
        }

        return outcome;
    }

    private static JsonObject Changes(NoteContent content, ReleaseRow release) => new()
    {
        ["areaId"] = content.AreaId,
        ["part"] = content.Part,
        ["cleared"] = content.Note is null,
        ["version"] = release.Version,
    };

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Saved the sheet entry of issue {IssueId} in release {ReleaseId} of project {ProjectId}, written by {Writer}")]
    private partial void LogSaved(Guid issueId, Guid releaseId, Guid projectId, string writer);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Set the tester note of part {Part} of release {ReleaseId} of project {ProjectId}, cleared {Cleared}")]
    private partial void LogNoteSet(Guid releaseId, Guid projectId, int part, bool cleared);

    [LoggerMessage(
        Level = LogLevel.Information, Message = "Asked for writing on release {ReleaseId} of project {ProjectId}: {Parts} part(s)")]
    private partial void LogAsked(Guid releaseId, Guid projectId, int parts);
}
