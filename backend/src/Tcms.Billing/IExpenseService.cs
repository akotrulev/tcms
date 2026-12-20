namespace Tcms.Billing;

/// <summary>A project's expenses. Public so the host's <c>seed-demo-data</c> writes through it (plan 033 D14).</summary>
public interface IExpenseService
{
    Task<BillingOutcome<IReadOnlyList<Tcms.Http.Contract.Expense>>> ListAsync(Guid userId, Guid projectId, DateOnly? from, DateOnly? to, CancellationToken cancellationToken);

    Task<BillingOutcome<Tcms.Http.Contract.Expense>> RecordAsync(Guid userId, ExpenseBody body, CancellationToken cancellationToken);
}
