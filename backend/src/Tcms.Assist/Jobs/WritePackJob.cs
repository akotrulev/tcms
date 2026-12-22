using System.Globalization;
using System.Text.Json.Nodes;
using Tcms.Assist.Persistence;
using Tcms.Tenancy;

namespace Tcms.Assist.Jobs;

/// <summary>
/// Writing the sheet entries of one part of a cut release (plan 044): what a run is queued as, what it is told, and the signal a
/// finished one raises.
/// </summary>
internal sealed class WritePackJob(IOutbox outbox) : IAiJobKind
{
    public const string KindName = "pack.write";

    private const string Aggregate = "release";
    private const string InstructionsResource = "Tcms.Assist.Jobs.WritePack.md";
    private const string ReleaseInput = "releaseId";
    private const string AreaInput = "area";
    private const string PartInput = "part";

    public string Name => KindName;

    public string Title => "Write what to check for a release";

    public IReadOnlyList<string> Tools { get; } = ["tcms_read_pack", "tcms_write_pack", "tcms_open_doc_page"];

    /// <summary>One open job per part of a release, which is its subject.</summary>
    public static AiJobRequest RequestOf(PackWriteRequested requested, PackWritePart part)
    {
        ArgumentNullException.ThrowIfNull(requested);
        ArgumentNullException.ThrowIfNull(part);
        var input = new JsonObject
        {
            [ReleaseInput] = requested.ReleaseId,
            [AreaInput] = part.Area,
            [PartInput] = part.Part,
        };
        return new AiJobRequest(
            requested.ProjectId, KindName, requested.RequestedBy, requested.Unattended,
            $"{requested.ReleaseId:D}:{part.Key}", input)
        {
            SubjectId = requested.ReleaseId,
            SubjectKey = part.Key,
        };
    }

    /// <summary>The standing instructions, then which part this run writes, as the tools name it.</summary>
    public string Instructions(AiJobSubject subject)
    {
        ArgumentNullException.ThrowIfNull(subject);
        using var stream = typeof(WritePackJob).Assembly.GetManifestResourceStream(InstructionsResource)
                           ?? throw new InvalidOperationException($"{InstructionsResource} is not embedded in the assembly.");
        using var reader = new StreamReader(stream);
        var part = subject.Input.GetProperty(PartInput).GetInt32().ToString(CultureInfo.InvariantCulture);
        return $"""
            {reader.ReadToEnd().TrimEnd()}

            ## This run

            - `release`: `{subject.Input.GetProperty(ReleaseInput).GetString()}`
            - `area`: `{subject.Input.GetProperty(AreaInput).GetString()}`
            - `part`: `{part}`
            """;
    }

    /// <summary>A failed or cancelled run asks for nothing more: a retry writes the rest.</summary>
    public Task EndedAsync(AiJobEnd end, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(end);
        if (end is { Status: AiJobStatus.Done, SubjectId: { } releaseId, SubjectKey: { } key, StartedAt: { } startedAt })
        {
            var part = PackWritePart.FromKey(key);
            outbox.Record(
                Aggregate, releaseId, OutboxEvents.PackJobFinished,
                new PackJobFinished(
                    end.ProjectId, releaseId, part.AreaId, part.Part, end.RequestedBy, end.Unattended, startedAt));
        }

        return Task.CompletedTask;
    }
}
