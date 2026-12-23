using System.Text.Json.Nodes;

namespace Tcms.Assist.Jobs;

/// <summary>
/// Writing a project's digest (plan 049): what a run is queued as and what it is told. The run reads Home and writes the
/// digest through its tools, so nothing is left to do when it ends.
/// </summary>
internal sealed class WriteDigestJob : IAiJobKind
{
    public const string KindName = "digest.write";

    private const string InstructionsResource = "Tcms.Assist.Jobs.WriteDigest.md";

    public string Name => KindName;

    /// <summary>Each request names its project's key instead: <see cref="TitleOf"/>.</summary>
    public string Title => "Write a project's digest";

    public IReadOnlyList<string> Tools { get; } = ["tcms_read_home", "tcms_write_digest"];

    public static string TitleOf(string projectKey) => $"Digest — {projectKey}";

    /// <summary>The server agent's daily job: the 24 hours before <paramref name="now"/>, asked by nobody.</summary>
    public static AiJobRequest DailyRequestOf(Guid projectId, string projectKey, DateTimeOffset now) =>
        RequestOf(projectId, projectKey, askedBy: null, unattended: true, now.AddDays(-1), now);

    /// <summary>A person's job, run on their own key.</summary>
    public static AiJobRequest AskedRequestOf(
        Guid projectId, string projectKey, Guid askedBy, DateTimeOffset periodFrom, DateTimeOffset now) =>
        RequestOf(projectId, projectKey, askedBy, unattended: false, periodFrom, now);

    public string Instructions(AiJobSubject subject)
    {
        using var stream = typeof(WriteDigestJob).Assembly.GetManifestResourceStream(InstructionsResource)
                           ?? throw new InvalidOperationException($"{InstructionsResource} is not embedded in the assembly.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    public Task EndedAsync(AiJobEnd end, CancellationToken cancellationToken) => Task.CompletedTask;

    /// <summary>One open digest job a project, whoever asked: the dedupe key is the kind.</summary>
    private static AiJobRequest RequestOf(
        Guid projectId, string projectKey, Guid? askedBy, bool unattended, DateTimeOffset periodFrom, DateTimeOffset periodTo)
    {
        ArgumentException.ThrowIfNullOrEmpty(projectKey);
        var input = new JsonObject
        {
            [nameof(periodFrom)] = periodFrom.ToUniversalTime(),
            [nameof(periodTo)] = periodTo.ToUniversalTime(),
        };
        return new AiJobRequest(projectId, KindName, askedBy, unattended, KindName, input) { Title = TitleOf(projectKey) };
    }
}
