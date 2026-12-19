namespace Tcms.Billing;

/// <summary>A project's budget. Public so the host's <c>seed-demo-data</c> writes through it (plan 033 D14).</summary>
public interface IBudgetService
{
    Task<BillingOutcome<Tcms.Http.Contract.Budget>> SetAsync(Guid userId, Guid projectId, BudgetBody body, CancellationToken cancellationToken);
}
