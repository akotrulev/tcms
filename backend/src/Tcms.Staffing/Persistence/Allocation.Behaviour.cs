namespace Tcms.Staffing.Persistence;

/// <summary>The Java <c>Allocation</c>'s factory and its one mutator. The person and the project never move.</summary>
public sealed partial class Allocation
{
    /// <param name="companyId">The open company, never a request value.</param>
    internal static Allocation Of(
        Guid id, Guid companyId, Guid projectId, Guid personId, AllocationTerms terms, Guid by, DateTimeOffset now)
    {
        var allocation = new Allocation
        {
            Id = id,
            CompanyId = companyId,
            ProjectId = projectId,
            PersonId = personId,
            CreatedAt = now.UtcDateTime,
            CreatedBy = by,
        };
        allocation.Set(terms, by, now);
        return allocation;
    }

    internal void Amend(AllocationTerms terms, Guid by, DateTimeOffset now)
    {
        Set(terms, by, now);
        LockVersion++;
    }

    internal AllocationTerms Terms() => new(Percent, StartsOn, EndsOn, Note);

    private void Set(AllocationTerms terms, Guid by, DateTimeOffset now)
    {
        Percent = checked((short)terms.Percent);
        StartsOn = terms.StartsOn;
        EndsOn = terms.EndsOn;
        Note = terms.Note;
        UpdatedAt = now.UtcDateTime;
        UpdatedBy = by;
    }
}
