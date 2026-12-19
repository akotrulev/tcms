using Tcms.Http.Contract;

namespace Tcms.Staffing;

/// <summary><c>AbsenceInput</c> with every member nullable, so that an absent one is answered under its own field.</summary>
internal sealed record AbsenceBody(DateOnly? StartsOn, DateOnly? EndsOn, string? Kind, double? DayFraction, string? Note)
{
    /// <summary>Whether <see cref="Kind"/> is absent or one the contract lists, spelt exactly.</summary>
    public bool HasReadableKind() => Kind is null || Enum.GetNames<AbsenceKind>().Contains(Kind, StringComparer.Ordinal);
}
