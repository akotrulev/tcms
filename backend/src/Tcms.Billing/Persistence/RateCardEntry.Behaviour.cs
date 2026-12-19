namespace Tcms.Billing.Persistence;

/// <summary>One rung of a card's ladder. Never updated: a card's replacement deletes its rungs and writes them again.</summary>
public sealed partial class RateCardEntry
{
    public static RateCardEntry Create(
        Guid id,
        Guid companyId,
        Guid rateCardId,
        string scope,
        Guid? personId,
        Guid? roleId,
        decimal hourlyRate,
        DateOnly effectiveFrom,
        DateTimeOffset now) => new()
        {
            Id = id,
            CompanyId = companyId,
            RateCardId = rateCardId,
            Scope = scope,
            PersonId = personId,
            RoleId = roleId,
            HourlyRate = hourlyRate,
            EffectiveFrom = effectiveFrom,
            CreatedAt = now.UtcDateTime,
        };
}
