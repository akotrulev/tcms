using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using BudgetRow = Tcms.Billing.Persistence.Budget;
using BudgetView = Tcms.Http.Contract.Budget;
using ProjectEntity = Tcms.Project.Persistence.Project;

namespace Tcms.Billing;

/// <summary>
/// Budgets and the two readings of their burn — the Java <c>BudgetService</c>. The list is the money view, behind
/// <c>billing:read</c>. The burn is the project view, behind <c>project:read</c>, and is safe there because its schema has no amount
/// and no currency at all (019 D-h). The writes are company-wide, so a Project Manager reads a burn and sets no budget.
/// </summary>
internal sealed class BudgetService(
    TcmsDbContext db,
    IProjectAccess access,
    ProjectScope scope,
    IClientDirectory clients,
    ApprovedTimeFacts hours,
    RateCardService rateCards,
    PersonRoles personRoles,
    ICompanyContext companyContext,
    TimeProvider time,
    IIdGenerator ids) : IBudgetService
{
    private const string Read = "billing:read";
    private const string Write = "billing:budget";
    private const string ReadProject = "project:read";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    /// <summary>The projects that have a budget, by project name; a project without one has no row.</summary>
    public async Task<BillingOutcome<IReadOnlyList<BudgetView>>> ListAsync(
        Guid userId, Guid? clientId, CancellationToken cancellationToken)
    {
        if (!await access.CanDoInCompanyAsync(userId, Read, cancellationToken))
        {
            return new BillingOutcome<IReadOnlyList<BudgetView>>.Forbidden();
        }

        var query = db.Set<ProjectEntity>().AsNoTracking();
        if (clientId is { } only)
        {
            query = query.Where(project => project.ClientId == only);
        }

        var projects = await query.OrderBy(project => project.Name).ThenBy(project => project.Id).ToListAsync(cancellationToken);
        Guid[] projectIds = [.. projects.Select(project => project.Id)];
        var budgets = await db.Set<BudgetRow>().AsNoTracking()
            .Where(budget => projectIds.Contains(budget.ProjectId))
            .ToDictionaryAsync(budget => budget.ProjectId, cancellationToken);
        return new BillingOutcome<IReadOnlyList<BudgetView>>.Written(
            await ViewsAsync([.. projects.Where(project => budgets.ContainsKey(project.Id))], budgets, cancellationToken));
    }

    /// <summary>A project with no budget answers its hours and a null basis; 404 is for a project that is not there.</summary>
    public async Task<BillingOutcome<BudgetBurn>> BurnAsync(Guid userId, Guid projectId, CancellationToken cancellationToken)
    {
        using var activity = BillingTelemetry.Source.StartActivity(BillingTelemetry.BudgetBurnSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, CompanyId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        activity?.SetTag(TelemetryAttributes.ProjectId, projectId);

        var gate = await scope.GateAsync(userId, projectId, ReadProject, cancellationToken);
        activity?.SetTag(TelemetryAttributes.Outcome, gate switch
        {
            ProjectScope.Gate.Allowed => "answered",
            ProjectScope.Gate.Denied => "forbidden",
            _ => "missing",
        });
        if (gate != ProjectScope.Gate.Allowed)
        {
            return Refused<BudgetBurn>(gate);
        }

        var approved = (await hours.ApprovedHoursOnAsync([projectId], cancellationToken)).GetValueOrDefault(projectId);
        if (await db.Set<BudgetRow>().AsNoTracking()
                .SingleOrDefaultAsync(row => row.ProjectId == projectId, cancellationToken) is not { } budget)
        {
            return new BillingOutcome<BudgetBurn>.Written(new BudgetBurn(decimal.ToDouble(approved), null, null, null));
        }

        var basis = Enum.Parse<BudgetBasis>(budget.Basis);
        var priced = basis == BudgetBasis.MONEY
            ? (await PricedForAsync(
                [await db.Set<ProjectEntity>().AsNoTracking().SingleAsync(row => row.Id == projectId, cancellationToken)],
                cancellationToken)).GetValueOrDefault(projectId)
            : null;
        var percent = Burn.Percent(basis, budget.Amount, budget.Currency, approved, priced);
        return new BillingOutcome<BudgetBurn>.Written(new BudgetBurn(
            decimal.ToDouble(approved),
            basis,
            basis == BudgetBasis.HOURS ? decimal.ToDouble(budget.Amount) : null,
            Number(percent)));
    }

    /// <summary>A target state: the project's first budget, or the replacement of the one it has.</summary>
    public async Task<BillingOutcome<BudgetView>> SetAsync(
        Guid userId, Guid projectId, BudgetBody body, CancellationToken cancellationToken)
    {
        var gate = await scope.CompanyWideGateAsync(userId, projectId, Write, cancellationToken);
        if (gate != ProjectScope.Gate.Allowed)
        {
            return Refused<BudgetView>(gate);
        }

        var (edit, refusal) = BudgetEdit.Validate(body);
        if (edit is null)
        {
            return new BillingOutcome<BudgetView>.Invalid(refusal!.Field, refusal.Message);
        }

        BudgetRow budget;
        await using (var transaction = await db.Database.BeginTransactionAsync(cancellationToken))
        {
            await db.LockUntilCommitAsync($"budget:{projectId:D}", cancellationToken);
            var now = time.GetUtcNow();
            if (await db.Set<BudgetRow>().SingleOrDefaultAsync(row => row.ProjectId == projectId, cancellationToken) is { } stored)
            {
                stored.Apply(edit.Basis.ToString(), edit.Amount, edit.Currency, now);
                budget = stored;
            }
            else
            {
                budget = BudgetRow.Create(
                    ids.NewId(), CompanyId, projectId, edit.Basis.ToString(), edit.Amount, edit.Currency, now);
                db.Add(budget);
            }

            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                return new BillingOutcome<BudgetView>.Stale("budget");
            }

            await transaction.CommitAsync(cancellationToken);
        }

        var project = await db.Set<ProjectEntity>().AsNoTracking().SingleAsync(row => row.Id == projectId, cancellationToken);
        var views = await ViewsAsync([project], new Dictionary<Guid, BudgetRow> { [projectId] = budget }, cancellationToken);
        return new BillingOutcome<BudgetView>.Written(views[0]);
    }

    /// <summary>Removed whether or not there was one: the target state is the same.</summary>
    public async Task<BillingOutcome<Guid>> ClearAsync(Guid userId, Guid projectId, CancellationToken cancellationToken)
    {
        var gate = await scope.CompanyWideGateAsync(userId, projectId, Write, cancellationToken);
        if (gate != ProjectScope.Gate.Allowed)
        {
            return Refused<Guid>(gate);
        }

        await db.Set<BudgetRow>().Where(budget => budget.ProjectId == projectId).ExecuteDeleteAsync(cancellationToken);
        return new BillingOutcome<Guid>.Removed();
    }

    /// <summary>
    /// The budgets among <paramref name="projectIds"/>, by project name: an invoice's budget effect. It gates nothing, because the
    /// caller has already been asked for <c>billing:read</c> or a key that carries it.
    /// </summary>
    public async Task<IReadOnlyList<BudgetView>> ViewsForAsync(
        IReadOnlyCollection<Guid> projectIds, CancellationToken cancellationToken)
    {
        if (projectIds.Count == 0)
        {
            return [];
        }

        var budgets = await db.Set<BudgetRow>().AsNoTracking()
            .Where(budget => projectIds.Contains(budget.ProjectId))
            .ToDictionaryAsync(budget => budget.ProjectId, cancellationToken);
        Guid[] budgeted = [.. budgets.Keys];
        var projects = await db.Set<ProjectEntity>().AsNoTracking()
            .Where(project => budgeted.Contains(project.Id))
            .OrderBy(project => project.Name).ThenBy(project => project.Id)
            .ToListAsync(cancellationToken);
        return await ViewsAsync(projects, budgets, cancellationToken);
    }

    private static BillingOutcome<T> Refused<T>(ProjectScope.Gate gate) =>
        gate == ProjectScope.Gate.Denied ? new BillingOutcome<T>.Forbidden() : new BillingOutcome<T>.Missing();

    private static double? Number(decimal? value) => value is { } present ? decimal.ToDouble(present) : null;

    /// <summary>The money view of projects that each have a budget in <paramref name="budgets"/>, in the order given.</summary>
    private async Task<IReadOnlyList<BudgetView>> ViewsAsync(
        IReadOnlyList<ProjectEntity> projects,
        IReadOnlyDictionary<Guid, BudgetRow> budgets,
        CancellationToken cancellationToken)
    {
        var approved = await hours.ApprovedHoursOnAsync([.. projects.Select(project => project.Id)], cancellationToken);
        var priced = await PricedForAsync(projects, cancellationToken);
        var names = await clients.NamesOfAsync(
            [.. projects.Select(project => project.ClientId).OfType<Guid>().Distinct()], cancellationToken);
        return
        [
            .. projects.Select(project =>
            {
                var budget = budgets[project.Id];
                var basis = Enum.Parse<BudgetBasis>(budget.Basis);
                var worked = approved.GetValueOrDefault(project.Id);
                var value = priced.GetValueOrDefault(project.Id);
                return new BudgetView(
                    basis == BudgetBasis.HOURS ? decimal.ToDouble(budget.Amount) : null,
                    basis == BudgetBasis.MONEY ? BillingViews.Money(new Money(budget.Amount, budget.Currency!)) : null,
                    decimal.ToDouble(worked),
                    basis,
                    Number(Burn.Percent(basis, budget.Amount, budget.Currency, worked, value)),
                    project.ClientId is { } clientId && names.TryGetValue(clientId, out var name)
                        ? new ClientRef(clientId, name)
                        : null,
                    value is null ? null : BillingViews.Money(value),
                    project.Id,
                    project.Key,
                    project.Name);
            }),
        ];
    }

    /// <summary>
    /// What each project's approved hours are worth; a project with no client, or whose client has no card, has no entry. Priced an
    /// entry at a time, because the rate depends on who logged the hour and when, with each lookup made once for the batch.
    /// </summary>
    private async Task<IReadOnlyDictionary<Guid, Money>> PricedForAsync(
        IReadOnlyList<ProjectEntity> projects, CancellationToken cancellationToken)
    {
        var cards = await rateCards.CardsForAsync(
            [.. projects.Select(project => project.ClientId).OfType<Guid>().Distinct()], cancellationToken);
        var cardOf = projects
            .Where(project => project.ClientId is { } clientId && cards.ContainsKey(clientId))
            .ToDictionary(project => project.Id, project => cards[project.ClientId!.Value]);
        if (cardOf.Count == 0)
        {
            return new Dictionary<Guid, Money>();
        }

        var entries = await hours.ApprovedOnAsync([.. cardOf.Keys], cancellationToken);
        var held = await personRoles.HeldByAsync([.. entries.Select(entry => entry.PersonId).Distinct()], cancellationToken);
        var byProject = entries.ToLookup(entry => entry.ProjectId);
        return cardOf.ToDictionary(
            project => project.Key,
            project => new Money(
                TcmsDecimal.HalfUp(
                    byProject[project.Key].Sum(entry =>
                        entry.Hours * (PricingService.RateFor(
                            project.Value.Entries, held, entry.PersonId, entry.ProjectId, entry.SpentOn)?.Rate ?? 0m)),
                    2),
                project.Value.Currency));
    }
}
