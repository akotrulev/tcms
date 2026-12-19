namespace Tcms.Reporting.Persistence;

public sealed partial class ReportDefinition
{
    /// <summary>
    /// A new saved report, owned by the person saving it. There is no schedule and no team to share it with: nothing runs the
    /// first and v1 has no way to do the second, so neither column gets a writer.
    /// </summary>
    /// <param name="id">The row's id.</param>
    /// <param name="companyId">The owning company.</param>
    /// <param name="projectId">The project the report is about.</param>
    /// <param name="type">A type this server can compute.</param>
    /// <param name="name">What its owner will recognise it by.</param>
    /// <param name="parameters">The selection as JSON object text, stored as sent.</param>
    /// <param name="ownerId">The person saving it.</param>
    /// <param name="now">When it was saved.</param>
    public static ReportDefinition Create(
        Guid id, Guid companyId, Guid projectId, string type, string name, string parameters, Guid ownerId, DateTimeOffset now) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            ProjectId = projectId,
            Type = type,
            Name = name,
            Parameters = parameters,
            OwnerId = ownerId,
            CreatedAt = now.UtcDateTime,
        };
}
