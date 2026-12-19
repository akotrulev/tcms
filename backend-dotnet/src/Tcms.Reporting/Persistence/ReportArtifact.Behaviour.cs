namespace Tcms.Reporting.Persistence;

public sealed partial class ReportArtifact
{
    /// <summary>
    /// The row for bytes a job has already stored. It is never edited afterwards: regenerating a report makes a new one, so a
    /// link in circulation keeps saying what it said.
    /// </summary>
    /// <param name="id">The row's id, which the download URL names.</param>
    /// <param name="job">The job that produced the bytes; its selection is frozen onto the row.</param>
    /// <param name="format">What the bytes are.</param>
    /// <param name="storageKey">Where the report store holds them.</param>
    /// <param name="dataWatermark">How fresh the data behind the numbers was.</param>
    /// <param name="now">When it was produced.</param>
    internal static ReportArtifact Of(
        Guid id, ReportJob job, ReportFormat format, string storageKey, DateTimeOffset dataWatermark, DateTimeOffset now) =>
        new()
        {
            Id = id,
            CompanyId = job.CompanyId,
            DefinitionId = job.DefinitionId,
            Format = format.ToString(),
            StorageKey = storageKey,
            FilterSnapshot = job.Parameters,
            DataWatermark = dataWatermark.UtcDateTime,
            GeneratedBy = job.RequestedBy,
            GeneratedAt = now.UtcDateTime,
        };
}
