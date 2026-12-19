using System.Diagnostics;
using System.Net;
using System.Text.Json;
using RestSharp;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;
using Tcms.Tracker.Imports;
using SourceProject = Tcms.Tracker.Imports.SourceProject;

namespace Tcms.IntegrationTests.Tracker;

/// <summary>
/// The run behaviour no ported Java test reaches: the history, a replayed <c>Idempotency-Key</c>, the refusals that need the
/// database, and a writer meeting a matched assignee, a taken key or a status nobody was asked about.
/// </summary>
[TestFixture]
[Category("DotnetOnly")]
public sealed class ImportRunHistoryTests : ImportFixture
{
    private const int Issues = 2;

    private ImportWorld lead = null!;
    private ImportInput run = null!;

    private ImportClient Imports => Api.Imports(lead.Session);

    [SetUp]
    public async Task SeedTheProject()
    {
        lead = await SeedImportProjectAsync("IMHS", "Import History", "Leonora Lead", RoleIds.TestLead);
        HoldTheStorefront(Issues);
        var target = await Rows.FirstStatusIdAsync(lead.CompanyId, lead.ProjectId, Cancellation);
        run = ImportRequests.Run(lead.ProjectId, target, ImportRequests.Defaults());
    }

    [Test]
    public async Task Should_ListTheProjectsRunsNewestFirst_When_TwoHaveRun()
    {
        Hold("SECOND", SourceSnapshots.Of("SEC", Issues));
        var flow = new ImportFlow(Imports, Cancellation);
        var first = await flow.CompletedAsync(run);
        var second = await flow.CompletedAsync(run with { SourceProjectKey = "SECOND" });

        var response = await SendAsync(new RestRequest($"/api/v1/imports?projectId={lead.ProjectId:D}"));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var listed = ApiClient.Deserialize<List<ImportRunSummary>>(response);
        Assert.Multiple(() =>
        {
            Assert.That(listed.Select(summary => summary.Id), Is.EqualTo(new[] { second.Id, first.Id }));
            Assert.That(listed[1].StatusesMapped, Is.EqualTo(2));
            Assert.That(listed[1].DroppedFieldCount, Is.EqualTo(first.DroppedFields.Count));
            Assert.That(second.ReleasesCreated, Is.EqualTo(first.ReleasesCreated), "the version is reused, not refused");
        });
    }

    [Test]
    public async Task Should_AnswerTheFirstRun_When_ItsIdempotencyKeyIsReplayedForTheSameProject()
    {
        var accepted = await StartAsync(run, "one-intent");
        var first = ApiClient.Deserialize<ImportRun>(accepted);
        await ImportRunPoller.AwaitTerminalAsync(Imports, first.Id, Cancellation);
        var other = await Seed.TrackerProjectAsync(lead.CompanyId, "IMHO", "Another", Cancellation);
        var admin = await Seed.TrackerMemberAsync(
            lead.CompanyId, "Otto Other", RoleIds.TestLead, [other], Cancellation);

        var replayed = await StartAsync(run, "one-intent");
        var elsewhere = await StartAsync(
            run with { ProjectId = other }, "one-intent", await SessionAsync(admin, lead.CompanyId));

        var runs = await Rows.RunCountAsync(lead.CompanyId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(accepted.StatusCode, Is.EqualTo(HttpStatusCode.Accepted), accepted.Content);
            Assert.That(replayed.StatusCode, Is.EqualTo(HttpStatusCode.OK), replayed.Content);
            Assert.That(ApiClient.Deserialize<ImportRun>(replayed).Id, Is.EqualTo(first.Id));
            Assert.That(elsewhere.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), elsewhere.Content);
            Assert.That(ApiClient.FieldErrors(elsewhere, "Idempotency-Key"), Is.Not.Empty);
            Assert.That(runs, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task Should_RefuseBeforeRecordingARun_When_TheRequestCannotBeRun()
    {
        Source.Holding(new SourceProject("HUGE", "Too large", 5001), SourceSnapshots.Of("HUGE", 1));

        var noProject = await Imports.StartRawAsync(run with { ProjectId = Guid.Empty }, Cancellation);
        var overCap = await Imports.StartRawAsync(run with { SourceProjectKey = "HUGE" }, Cancellation);
        var foreign = await Imports.StartRawAsync(
            run with { StatusMapping = [new("New", Ids.NewId()), new("Awaiting Triage", Ids.NewId())] }, Cancellation);
        var longKey = await StartAsync(run, new string('k', 201));
        var unshaped = await Imports.StartRawAsync(run with { StatusMapping = [] }, Cancellation);
        var unknown = await Imports.ReportRawAsync(Ids.NewId(), Cancellation);
        var unnamed = await SendAsync(
            new RestRequest("/api/v1/imports", Method.Post).AddStringBody("{}", ContentType.Json));

        var runs = await Rows.RunCountAsync(lead.CompanyId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.FieldErrors(unnamed, "projectId"), Is.Not.Empty);
            Assert.That(noProject.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), noProject.Content);
            Assert.That(ApiClient.FieldErrors(overCap, "sourceProjectKey"), Has.Some.Contains("at most 5000"));
            Assert.That(ApiClient.FieldErrors(foreign, "statusMapping"), Has.Some.Contains("do not belong"));
            Assert.That(ApiClient.FieldErrors(longKey, "Idempotency-Key"), Is.Not.Empty);
            Assert.That(ApiClient.FieldErrors(unshaped, "statusMapping"), Is.Not.Empty);
            Assert.That(unknown.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), unknown.Content);
            Assert.That(runs, Is.Zero);
        });
    }

    [Test]
    public async Task Should_AssignOnlyWhoMayOpenTheProject_When_TheSourceNamesMembers()
    {
        var flow = new ImportFlow(Imports, Cancellation);
        var email = (await flow.CompletedAsync(run)).StartedBy!.Email!;
        var outsider = await Seed.TrackerMemberAsync(lead.CompanyId, "No Grant", Cancellation);
        var outsiderEmail = (await ReadAsync("SELECT email::text FROM app_user WHERE id = @id", outsider)).Single();
        var basis = SourceSnapshots.Of("TWO", Issues);
        Hold("TWO", basis with
        {
            Issues =
            [
                basis.Issues[0] with { AssigneeEmail = email.ToUpperInvariant(), ReporterEmail = email, CreatedAt = null },
                basis.Issues[1] with { AssigneeEmail = outsiderEmail, ParentKey = "TWO-1", Labels = [], FixVersions = [] },
            ],
            People = [new SourcePerson("Lead", email), new SourcePerson("Outsider", outsiderEmail), new SourcePerson("Nobody", null)],
        });

        var report = await flow.CompletedAsync(run with { SourceProjectKey = "TWO", Options = new ImportOptions(true, false) });

        var written = await ReadAsync(
            """
            SELECT concat_ws(' ', i.issue_key, coalesce(i.assignee_id = @id, false)::text, (i.parent_id IS NOT NULL)::text)
              FROM issue i WHERE i.issue_key LIKE 'TWO-%' ORDER BY i.issue_key
            """,
            lead.UserId);
        Assert.Multiple(() =>
        {
            Assert.That(written, Is.EqualTo(new[] { "TWO-1 true false", "TWO-2 false true" }));
            Assert.That(report.People.Select(person => person.Matched), Is.EqualTo(new[] { true, true, false }));
            Assert.That(report.LabelsCreated, Is.EqualTo(2), "the label already there and the sprint's");
        });
    }

    [Test]
    public async Task Should_TraceTheRunUnderTheRequestThatStartedIt_When_ItCompletes()
    {
        var finished = new TaskCompletionSource<Activity>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var listener = new ActivityListener
        {
            ShouldListenTo = static _ => true,
            Sample = static (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity =>
            {
                if (activity.OperationName == "tracker.import.run"
                    && Equals(activity.GetTagItem("tcms.project.id"), lead.ProjectId))
                {
                    finished.TrySetResult(activity);
                }
            },
        };
        ActivitySource.AddActivityListener(listener);

        await new ImportFlow(Imports, Cancellation).CompletedAsync(run);
        var span = await finished.Task.WaitAsync(TimeSpan.FromSeconds(20), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(span.ParentSpanId, Is.Not.EqualTo(default(ActivitySpanId)));
            Assert.That(span.GetTagItem("outcome"), Is.EqualTo("completed"));
            Assert.That(span.GetTagItem("provider"), Is.EqualTo("jira_cloud"));
        });
    }

    [Test]
    public async Task Should_EndFailedSayingWhy_When_AKeyIsTakenOrAStatusWasNeverOffered()
    {
        var flow = new ImportFlow(Imports, Cancellation);
        await flow.CompletedAsync(run);
        Hold("TWIN", SourceSnapshots.Of("PROJ", Issues));
        var basis = SourceSnapshots.Of("NEW", 1);
        Hold("LATE", basis with { Issues = [basis.Issues[0] with { StatusName = "Surprise" }] });

        var (_, taken) = await flow.RunToTheEndAsync(run with { SourceProjectKey = "TWIN" });
        var (_, surprised) = await flow.RunToTheEndAsync(run with { SourceProjectKey = "LATE" });

        Assert.Multiple(() =>
        {
            Assert.That(taken.FailureReason, Does.Contain("no longer free").And.Contain("the project is unchanged"));
            Assert.That(surprised.FailureReason, Does.Contain("\"Surprise\"").And.Contain("the project is unchanged"));
            Assert.That((taken.Status, surprised.Status), Is.EqualTo((ImportRunStatus.FAILED, ImportRunStatus.FAILED)));
        });
    }

    private async Task<IReadOnlyList<string>> ReadAsync(string sql, Guid id)
    {
        await using var transaction = await CompanyTransaction.BeginAsync(
            Postgres.OwnerConnectionString, lead.CompanyId, Cancellation);
        return await transaction.QueryAsync(sql, reader => reader.GetString(0), Cancellation, ("id", id));
    }

    private void Hold(string key, SourceProjectSnapshot snapshot) =>
        Source.Holding(new SourceProject(key, key, snapshot.Issues.Count), snapshot);

    private Task<RestResponse> StartAsync(ImportInput input, string idempotencyKey, string? session = null) =>
        SendAsync(
            new RestRequest("/api/v1/imports", Method.Post)
                .AddStringBody(JsonSerializer.Serialize(input, TcmsJson.Options), ContentType.Json)
                .AddHeader("Idempotency-Key", idempotencyKey),
            session);

    private Task<RestResponse> SendAsync(RestRequest request, string? session = null) =>
        Api.ExecuteAsync(request.AddHeader("Authorization", $"Bearer {session ?? lead.Session}"), Cancellation);
}
