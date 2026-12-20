using Tcms.Http.Contract;
using EntryRow = Tcms.Billing.Persistence.RateCardEntry;

namespace Tcms.Billing;

/// <summary>
/// The rate ladder (019 D-d, plan 032 D5), the only place that answers "what is this hour worth". As of the day worked, never the
/// day invoiced: the entry naming the person; else one naming a role they hold on that project, the highest rate among their roles;
/// else the one for all roles. No entry effective that day is no rate, not zero.
/// </summary>
internal static class PricingService
{
    public static Priced? RateFor(
        IReadOnlyCollection<EntryRow> cardEntries, HeldRoles held, Guid personId, Guid projectId, DateOnly spentOn)
    {
        var effective = cardEntries.Where(entry => entry.EffectiveFrom <= spentOn).ToList();

        var rung = Current(effective.Where(entry => entry.Scope == nameof(RateCardScope.PERSON) && entry.PersonId == personId))
            ?? HighestRole(effective, held.On(personId, projectId))
            ?? Current(effective.Where(entry => entry.Scope == nameof(RateCardScope.ALL_ROLES)));

        return rung is null
            ? null
            : new Priced(rung.HourlyRate, Enum.Parse<RateCardScope>(rung.Scope), rung.PersonId, rung.RoleId);
    }

    /// <summary>
    /// Each role's current entry first, and only then the higher rate across roles: comparing every entry at once would let a
    /// superseded rate of one role beat the current rate of another.
    /// </summary>
    private static EntryRow? HighestRole(IReadOnlyList<EntryRow> effective, IReadOnlySet<Guid> heldRoleIds) =>
        effective
            .Where(entry => entry.Scope == nameof(RateCardScope.ROLE) && entry.RoleId is { } roleId && heldRoleIds.Contains(roleId))
            .GroupBy(entry => entry.RoleId)
            .Select(role => Current(role)!)
            .OrderByDescending(entry => entry.HourlyRate).ThenByDescending(entry => entry.Id)
            .FirstOrDefault();

    /// <summary>The latest effective date; where two share one, the higher rate, so one hour has one price on every read.</summary>
    private static EntryRow? Current(IEnumerable<EntryRow> entries) =>
        entries
            .OrderByDescending(entry => entry.EffectiveFrom)
            .ThenByDescending(entry => entry.HourlyRate)
            .ThenByDescending(entry => entry.Id)
            .FirstOrDefault();
}
