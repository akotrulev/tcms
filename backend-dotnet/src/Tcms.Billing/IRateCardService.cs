namespace Tcms.Billing;

/// <summary>Rate cards. Public so the host's <c>seed-demo-data</c> writes through it (plan 033 D14).</summary>
public interface IRateCardService
{
    Task<BillingOutcome<IReadOnlyList<Tcms.Http.Contract.RateCardSlot>>> ListAsync(Guid userId, CancellationToken cancellationToken);

    Task<BillingOutcome<Tcms.Http.Contract.RateCard>> CreateAsync(Guid userId, RateCardBody body, CancellationToken cancellationToken);
}
