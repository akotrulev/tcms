namespace Tcms.Tracker.Imports;

/// <summary>The body of <c>POST /imports</c> as sent, every member nullable so that an absent one is a named <c>400</c>.</summary>
internal sealed class ImportStartBody
{
    public Guid? ProjectId { get; init; }

    public ImportConnectionBody? Connection { get; init; }

    public string? SourceProjectKey { get; init; }

    public IReadOnlyList<StatusMappingBody?>? StatusMapping { get; init; }

    public ImportOptionsBody? Options { get; init; }
}
