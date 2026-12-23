using System.Globalization;
using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using RestSharp;
using Tcms.Assist;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Assist;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Home;

/// <summary>A stored <c>digest.write</c> job, with the period its input carries.</summary>
public sealed record DigestJob(
    Guid Id,
    string Title,
    string? DedupeKey,
    string Status,
    bool Unattended,
    Guid? RequestedBy,
    string? Payer,
    Guid? PaidBy,
    DateTimeOffset PeriodFrom,
    DateTimeOffset PeriodTo);

/// <summary>
/// The base of Q5's tests (plan 049): plan 039's <see cref="AssistTest"/> (a host with AI on and its own fake clock at
/// 2026-12-16 09:00 UTC; Acme's <c>ALP</c> and <c>BET</c>, and Umbra). The daily queue is <see cref="IDigestQueue"/>
/// taken from a host, and the digest hour is the default, 04:00 UTC. A host's own scheduled job may run beside a test's
/// pass, so a test asserts the stored jobs and never the number a pass returns. No model is called.
/// </summary>
public abstract class DigestTest : AssistTest
{
    protected const string DigestKind = "digest.write";

    /// <summary>The first digest hour after the clock's start.</summary>
    protected static readonly DateTimeOffset DigestFirstHour = new(2026, 12, 17, 4, 0, 0, TimeSpan.Zero);

    // ---- the clock ----

    protected void DigestAdvanceTo(DateTimeOffset instant) => Host.Time.Advance(instant - Now);

    /// <summary>Past the instant of the changes just made, short of any digest hour.</summary>
    protected void DigestLetAMinutePass() => Host.Time.Advance(TimeSpan.FromMinutes(1));

    // ---- changes ----

    /// <summary>One issue change: the project's Manager files a task, which the audit trail records.</summary>
    protected async Task DigestChangeAsync(Guid projectId)
    {
        var (manager, company) = DigestManagerOf(projectId);
        var issues = Ai.Issues(await SessionAsync(manager, company));
        var type = await issues.TypeIdAsync(projectId, "Task", Cancellation);
        await issues.CreateAsync(IssueBodies.New(projectId, type, "Refunds can be paid out twice"), Cancellation);
    }

    // ---- the queue ----

    /// <summary>One pass of the daily queue of <paramref name="host"/>.</summary>
    protected static Task<int> DigestRunAsync(TcmsAppFactory host)
    {
        ArgumentNullException.ThrowIfNull(host);
        return host.Services.GetRequiredService<IDigestQueue>().RunAsync(Cancellation);
    }

    protected Task<int> DigestRunAsync() => DigestRunAsync(Host);

    // ---- the stored jobs ----

    protected static async Task<IReadOnlyList<DigestJob>> DigestJobsAsync(Guid projectId)
    {
        var rows = await Rows.RowsAsync(
            """
            SELECT id, title, dedupe_key, status, unattended, requested_by, payer, paid_by, input::text AS input
              FROM ai_job WHERE project_id = @project AND kind = 'digest.write' ORDER BY created_at, id
            """,
            Cancellation,
            ("project", projectId));
        return rows.Select(DigestJobOf).ToList();
    }

    protected static Task<long> DigestJobCountAsync() =>
        Rows.CountAsync("SELECT count(*) FROM ai_job WHERE kind = 'digest.write'", Cancellation);

    /// <summary>
    /// The gateway's claim of the waiting digest. The changes a test makes also queue sorting work, which the same claim
    /// would hand out, so every other kind is dropped first.
    /// </summary>
    protected async Task<AiJobClaimed> DigestServerClaimAsync()
    {
        await Rows.ExecuteAsync("DELETE FROM ai_job WHERE kind <> 'digest.write'", Cancellation);
        return await ClaimAsync();
    }

    // ---- a person's request ----

    protected async Task<RestResponse> DigestRequestRawAsync(Guid userId, Guid projectId, string? since = null) =>
        await new DigestClient(Ai, await SessionAsync(userId)).RequestRawAsync(projectId, since, Cancellation);

    /// <summary>The job <c>requestDigest</c> answers, expecting <c>202</c>.</summary>
    protected async Task<AiJob> DigestAskAsync(Guid userId, Guid projectId, string? since = null)
    {
        var response = await DigestRequestRawAsync(userId, projectId, since);
        Expect(response, HttpStatusCode.Accepted);
        return ApiClient.Deserialize<AiJob>(response);
    }

    // ---- the switch ----

    /// <summary>
    /// Saves a set-up server agent again, keeping its key; a null <paramref name="dailyDigest"/> is left out of the body.
    /// </summary>
    protected async Task<RestResponse> DigestSwitchRawAsync(Guid userId, Guid projectId, bool? dailyDigest)
    {
        var body = AgentBody(null);
        if (dailyDigest is { } value)
        {
            body.With("dailyDigest", value);
        }

        return await Ai.ServerAgents(await SessionAsync(userId)).SaveRawAsync(projectId, body, Cancellation);
    }

    private (Guid Manager, Guid Company) DigestManagerOf(Guid projectId)
    {
        if (projectId == World.UmbraProject)
        {
            return (World.Otto, World.Umbra);
        }

        return (projectId == World.Beta ? World.Bella : World.Mara, World.Company);
    }

    private static DigestJob DigestJobOf(IReadOnlyDictionary<string, object?> row)
    {
        using var input = JsonDocument.Parse((string)row["input"]!);
        return new DigestJob(
            (Guid)row["id"]!,
            (string)row["title"]!,
            (string?)row["dedupe_key"],
            (string)row["status"]!,
            (bool)row["unattended"]!,
            (Guid?)row["requested_by"],
            (string?)row["payer"],
            (Guid?)row["paid_by"],
            DigestInstant(input.RootElement, "periodFrom"),
            DigestInstant(input.RootElement, "periodTo"));
    }

    private static DateTimeOffset DigestInstant(JsonElement input, string name)
    {
        Assert.That(input.TryGetProperty(name, out var value), Is.True, $"the job's input has no {name}: {input}");
        return DateTimeOffset.Parse(value.GetString()!, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
    }
}
