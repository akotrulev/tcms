namespace Tcms.Tracker.Imports;

/// <summary>The body of <c>POST /imports/preview</c> as sent.</summary>
internal sealed class ImportPreviewBody
{
    public Guid? ProjectId { get; init; }

    public ImportConnectionBody? Connection { get; init; }

    public string? SourceProjectKey { get; init; }
}
