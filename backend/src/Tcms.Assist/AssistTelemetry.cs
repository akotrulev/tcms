using System.Diagnostics;
using System.Diagnostics.Metrics;
using Tcms.Http.Telemetry;

namespace Tcms.Assist;

/// <summary><c>Tcms.Assist</c>'s instruments. Bounded values only: no id, key, token, question or answer.</summary>
internal static class AssistTelemetry
{
    private static readonly ModuleTelemetry Module = TcmsTelemetry.For("Assist");

    /// <summary>In-app assistant credentials issued, by whether they are <c>bound</c> to a project.</summary>
    public static readonly Counter<long> Sessions = Module.Meter.CreateCounter<long>(
        "tcms.assist.sessions", "{session}", "In-app assistant credentials issued, by whether they are bound to a project.");

    /// <summary>Server agent settings written, by <c>change</c>: <c>saved</c> or <c>removed</c>.</summary>
    public static readonly Counter<long> ServerAgentChanges = Module.Meter.CreateCounter<long>(
        "tcms.assist.server_agent.changes", "{change}", "Server agent settings written, by the kind of change.");

    /// <summary>Digest jobs the daily queue stored.</summary>
    public static readonly Counter<long> DigestJobsQueued = Module.Meter.CreateCounter<long>(
        "tcms.assist.digest_jobs_queued", "{job}", "Digest jobs the daily queue stored.");

    public const string ClaimSpan = "assist.job.claim";

    public const string ResultSpan = "assist.job.result";

    public static ActivitySource Source => Module.Source;

    private static readonly Counter<long> Jobs = Module.Meter.CreateCounter<long>(
        "tcms.assist.jobs", "{job}", "AI job runs and ends, by outcome and who paid.");

    private static readonly Counter<long> Tokens = Module.Meter.CreateCounter<long>(
        "tcms.assist.tokens", "{token}", "Model tokens reported, by who paid.");

    /// <param name="outcome">A bounded word: claimed, done, failed, retry, key_refused, cancelled or expired.</param>
    /// <param name="payer">The job's payer, or null for one never claimed.</param>
    public static void Job(string outcome, string? payer) => Jobs.Add(
        1, new KeyValuePair<string, object?>("outcome", outcome), new KeyValuePair<string, object?>("payer", payer ?? "NONE"));

    public static void RunTokens(long tokens, string? payer) =>
        Tokens.Add(tokens, new KeyValuePair<string, object?>("payer", payer ?? "NONE"));
}
