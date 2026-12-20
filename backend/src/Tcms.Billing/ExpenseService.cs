using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using ExpenseRow = Tcms.Billing.Persistence.Expense;
using ExpenseView = Tcms.Http.Contract.Expense;
using ProjectEntity = Tcms.Project.Persistence.Project;

namespace Tcms.Billing;

/// <summary>Expenses, recorded and never invoiced (scope D24, 019 D-j) — the Java <c>ExpenseService</c>.</summary>
internal sealed class ExpenseService(
    TcmsDbContext db,
    IProjectAccess access,
    ICompanyContext companyContext,
    TimeProvider time,
    IIdGenerator ids) : IExpenseService
{
    private const string Read = "billing:read";
    private const string Record = "billing:expense";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    /// <summary>
    /// One project's costs, newest first. A project this company does not have answers an empty list and not a 404, which would be
    /// an oracle for ids in another tenancy.
    /// </summary>
    public async Task<BillingOutcome<IReadOnlyList<ExpenseView>>> ListAsync(
        Guid userId, Guid projectId, DateOnly? from, DateOnly? to, CancellationToken cancellationToken)
    {
        if (!await access.CanDoInCompanyAsync(userId, Read, cancellationToken))
        {
            return new BillingOutcome<IReadOnlyList<ExpenseView>>.Forbidden();
        }

        var query = db.Set<ExpenseRow>().AsNoTracking().Where(expense => expense.ProjectId == projectId);
        if (from is { } first)
        {
            query = query.Where(expense => expense.IncurredOn >= first);
        }

        if (to is { } last)
        {
            query = query.Where(expense => expense.IncurredOn <= last);
        }

        var rows = await query
            .OrderByDescending(expense => expense.IncurredOn)
            .ThenByDescending(expense => expense.CreatedAt)
            .ThenByDescending(expense => expense.Id)
            .ToListAsync(cancellationToken);
        var name = await db.Set<ProjectEntity>()
            .Where(project => project.Id == projectId)
            .Select(project => project.Name)
            .SingleOrDefaultAsync(cancellationToken);
        return new BillingOutcome<IReadOnlyList<ExpenseView>>.Written([.. rows.Select(row => View(row, name ?? string.Empty))]);
    }

    public async Task<BillingOutcome<ExpenseView>> RecordAsync(Guid userId, ExpenseBody body, CancellationToken cancellationToken)
    {
        if (!await access.CanDoInCompanyAsync(userId, Record, cancellationToken))
        {
            return new BillingOutcome<ExpenseView>.Forbidden();
        }

        var (edit, refusal) = ExpenseEdit.Validate(body);
        if (edit is null)
        {
            return new BillingOutcome<ExpenseView>.Invalid(refusal!.Field, refusal.Message);
        }

        // A 400 and not a 404: the foreign key ignores RLS, so this read is the check the constraint is not.
        var name = await db.Set<ProjectEntity>()
            .Where(project => project.Id == edit.ProjectId)
            .Select(project => project.Name)
            .SingleOrDefaultAsync(cancellationToken);
        if (name is null)
        {
            return new BillingOutcome<ExpenseView>.Invalid("projectId", "That project does not exist.");
        }

        var row = ExpenseRow.Create(
            ids.NewId(), CompanyId, edit.ProjectId, edit.IncurredOn, edit.Description, edit.Amount, edit.Currency, time.GetUtcNow());
        db.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return new BillingOutcome<ExpenseView>.Written(View(row, name));
    }

    public async Task<BillingOutcome<Guid>> DeleteAsync(Guid userId, Guid expenseId, CancellationToken cancellationToken)
    {
        if (!await access.CanDoInCompanyAsync(userId, Record, cancellationToken))
        {
            return new BillingOutcome<Guid>.Forbidden();
        }

        return await db.Set<ExpenseRow>().Where(expense => expense.Id == expenseId).ExecuteDeleteAsync(cancellationToken) == 0
            ? new BillingOutcome<Guid>.Missing()
            : new BillingOutcome<Guid>.Removed();
    }

    private static ExpenseView View(ExpenseRow row, string projectName) => new(
        BillingViews.Money(new Money(row.Amount, row.Currency)),
        row.Description,
        row.Id,
        BillingViews.Day(row.IncurredOn),
        row.ProjectId,
        projectName);
}
