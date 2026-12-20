namespace Tcms.Staffing.Persistence;

/// <summary>The Java <c>Absence</c>'s factory. A row is recorded and removed, never amended.</summary>
public sealed partial class Absence
{
    /// <param name="companyId">The open company, never a request value.</param>
    internal static Absence Record(
        Guid id, Guid companyId, Guid personId, AbsenceEdit edit, Guid by, DateTimeOffset now) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            PersonId = personId,
            StartsOn = edit.StartsOn,
            EndsOn = edit.EndsOn,
            Kind = edit.Kind.ToString(),
            DayFraction = edit.DayFraction,
            Note = edit.Note,
            CreatedAt = now.UtcDateTime,
            CreatedBy = by,
        };
}
