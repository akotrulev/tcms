using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Identity;
using Tcms.Identity.Persistence;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Asks the identity services the questions the Java tests asked their beans (plan 026 Q1): each call is one DI
/// scope of <paramref name="host"/> with its company set — a company, the instance, or deliberately nothing — the
/// .NET company context (plan 025 §5). The Java opened a <c>CompanyContext</c> and a transaction; a scope is both.
/// </summary>
public sealed class IdentityFlow(TcmsAppFactory host)
{
    public Task<PermissionSet> EvaluateAsync(Guid companyId, Guid userId, Guid projectId, CancellationToken cancellationToken) =>
        InCompanyAsync(companyId, (services, _) => Evaluator(services).EvaluateAsync(userId, projectId, cancellationToken));

    public Task<PermissionSet> EvaluateCompanyWideAsync(Guid companyId, Guid userId, CancellationToken cancellationToken) =>
        InCompanyAsync(companyId, (services, _) => Evaluator(services).EvaluateCompanyWideAsync(userId, cancellationToken));

    /// <summary>The SYSTEM term, asked in the instance scope: no company is open, as on the sign-in path.</summary>
    public Task<PermissionSet> EvaluateInstanceWideAsync(Guid userId, CancellationToken cancellationToken) =>
        InScopeAsync(context => context.EnterInstance(), (services, _) => Evaluator(services).EvaluateInstanceWideAsync(userId, cancellationToken));

    /// <summary>A project question in a scope whose company nobody set.</summary>
    public Task<PermissionSet> EvaluateWithNoCompanyAsync(Guid userId, Guid projectId, CancellationToken cancellationToken) =>
        InScopeAsync(_ => { }, (services, _) => Evaluator(services).EvaluateAsync(userId, projectId, cancellationToken));

    public Task<PermissionQualifier> QualifierOfAsync(
        Guid companyId, Guid userId, Guid projectId, string permissionKey, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId, (services, _) => Evaluator(services).QualifierOfAsync(userId, projectId, permissionKey, cancellationToken));

    /// <summary>The same project question twice in one scope.</summary>
    public Task<(PermissionSet First, PermissionSet Second)> EvaluateTwiceAsync(
        Guid companyId, Guid userId, Guid projectId, CancellationToken cancellationToken) =>
        InCompanyAsync(companyId, async (services, _) =>
        {
            var evaluator = Evaluator(services);
            var first = await evaluator.EvaluateAsync(userId, projectId, cancellationToken);
            var second = await evaluator.EvaluateAsync(userId, projectId, cancellationToken);
            return (first, second);
        });

    /// <summary>A project question and the company-wide one, in that order, in one scope.</summary>
    public Task<(PermissionSet OnProject, PermissionSet CompanyWide)> EvaluateBothScopesAsync(
        Guid companyId, Guid userId, Guid projectId, CancellationToken cancellationToken) =>
        InCompanyAsync(companyId, async (services, _) =>
        {
            var evaluator = Evaluator(services);
            var onProject = await evaluator.EvaluateAsync(userId, projectId, cancellationToken);
            var companyWide = await evaluator.EvaluateCompanyWideAsync(userId, cancellationToken);
            return (onProject, companyWide);
        });

    /// <summary>
    /// In one scope and one transaction that is rolled back: the answer before deleting grant
    /// <paramref name="assignmentId"/>, the answer after deleting it, and the answer after
    /// <see cref="IPermissionEvaluator.ForgetMemoizedAnswers"/>.
    /// </summary>
    public Task<(PermissionSet Before, PermissionSet AfterDelete, PermissionSet AfterForget)> RevokeInsideOneScopeAsync(
        Guid companyId, Guid userId, Guid projectId, Guid assignmentId, CancellationToken cancellationToken) =>
        InCompanyAsync(companyId, async (services, db) =>
        {
            var evaluator = Evaluator(services);
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            var before = await evaluator.EvaluateAsync(userId, projectId, cancellationToken);
            await services.GetRequiredService<IRoleAssignmentRepository>().DeleteAsync(assignmentId, cancellationToken);
            var afterDelete = await evaluator.EvaluateAsync(userId, projectId, cancellationToken);
            evaluator.ForgetMemoizedAnswers();
            var afterForget = await evaluator.EvaluateAsync(userId, projectId, cancellationToken);
            await transaction.RollbackAsync(cancellationToken);
            return (before, afterDelete, afterForget);
        });

    /// <summary>Deletes grant <paramref name="assignmentId"/> through the repository and commits.</summary>
    public Task<bool> RevokeAsync(Guid companyId, Guid assignmentId, CancellationToken cancellationToken) =>
        InCompanyAsync(companyId, async (services, _) =>
        {
            await services.GetRequiredService<IRoleAssignmentRepository>().DeleteAsync(assignmentId, cancellationToken);
            return true;
        });

    /// <summary>
    /// For each of <paramref name="personas"/> and every catalogue key, whether <c>EvaluateAsync</c> and
    /// <c>QualifierOfAsync</c> disagree — held with a <see cref="PermissionQualifier.None"/> qualifier, or not held with
    /// another one. Empty when the two questions agree everywhere.
    /// </summary>
    public async Task<IReadOnlyList<string>> QualifierDisagreementsAsync(
        Guid companyId, IReadOnlyList<Guid> personas, Guid projectId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(personas);
        var keys = await CatalogueKeysAsync();
        var disagreements = new List<string>();
        foreach (var persona in personas)
        {
            var held = await EvaluateAsync(companyId, persona, projectId, cancellationToken);
            foreach (var key in keys)
            {
                var qualifier = await QualifierOfAsync(companyId, persona, projectId, key, cancellationToken);
                if (held.Has(key) == (qualifier == PermissionQualifier.None))
                {
                    disagreements.Add($"{persona} {key}: held={held.Has(key)}, qualifier={qualifier}");
                }
            }
        }

        return disagreements;
    }

    /// <summary>Company-wide sets of each of <paramref name="userIds"/> in <paramref name="companyId"/>.</summary>
    public async Task<IReadOnlyDictionary<Guid, PermissionSet>> EvaluateCompanyWideEachAsync(
        Guid companyId, IEnumerable<Guid> userIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(userIds);
        var sets = new Dictionary<Guid, PermissionSet>();
        foreach (var userId in userIds)
        {
            sets[userId] = await EvaluateCompanyWideAsync(companyId, userId, cancellationToken);
        }

        return sets;
    }

    public Task<IReadOnlyCollection<string>> CatalogueKeysAsync() =>
        InScopeAsync(context => context.EnterInstance(), (services, _) =>
            Task.FromResult(services.GetRequiredService<IPermissionCatalogue>().Keys));

    /// <summary><see cref="PermissionSet.Of"/> over the host's catalogue.</summary>
    public Task<PermissionSet> PermissionSetOfAsync(IReadOnlyDictionary<string, PermissionQualifier> held) =>
        InScopeAsync(context => context.EnterInstance(), (services, _) =>
            Task.FromResult(PermissionSet.Of(services.GetRequiredService<IPermissionCatalogue>(), held)));

    public Task<bool> IsActiveMemberAsync(Guid companyId, Guid userId, CancellationToken cancellationToken) =>
        InCompanyAsync(companyId, (services, _) =>
            services.GetRequiredService<ICompanyMembershipRepository>().IsActiveMemberAsync(companyId, userId, cancellationToken));

    /// <summary>The companies the account may sign in to, asked before any company is chosen (the instance scope).</summary>
    public Task<IReadOnlyList<Guid>> CompanyIdsForUserAsync(Guid userId, CancellationToken cancellationToken) =>
        InScopeAsync(context => context.EnterInstance(), (services, _) =>
            services.GetRequiredService<ICompanyMembershipRepository>().FindCompanyIdsForUserAsync(userId, cancellationToken));

    /// <summary>
    /// Asks <see cref="ICompanyMembershipRepository.FindCompanyIdsForUserAsync"/> inside a transaction of a scope set
    /// to <paramref name="companyId"/>, then reads <c>app.current_company</c> on that same connection.
    /// </summary>
    public Task<string?> CompanyGucAfterLookupAsync(Guid companyId, Guid userId, CancellationToken cancellationToken) =>
        InCompanyAsync(companyId, async (services, db) =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            await services.GetRequiredService<ICompanyMembershipRepository>().FindCompanyIdsForUserAsync(userId, cancellationToken);
            var guc = await db.Database
                .SqlQuery<string?>($"SELECT nullif(current_setting('app.current_company', true), '') AS \"Value\"")
                .SingleAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return guc;
        });

    public Task<AppUser?> FindUserByEmailAsync(string email, CancellationToken cancellationToken) =>
        InScopeAsync(context => context.EnterInstance(), (services, _) =>
            services.GetRequiredService<IAppUserRepository>().FindByEmailAsync(email, cancellationToken));

    public Task<AppUser?> FindUserByIdAsync(Guid userId, CancellationToken cancellationToken) =>
        InScopeAsync(context => context.EnterInstance(), (services, _) =>
            services.GetRequiredService<IAppUserRepository>().FindByIdAsync(userId, cancellationToken));

    /// <summary>Saves an INVITED account through the repository, in the instance scope.</summary>
    public Task<bool> InviteUserAsync(Guid userId, string email, string canonicalName, CancellationToken cancellationToken) =>
        InScopeAsync(context => context.EnterInstance(), async (services, _) =>
        {
            await services.GetRequiredService<IAppUserRepository>().InviteAsync(userId, email, canonicalName, cancellationToken);
            return true;
        });

    public Task<IReadOnlyList<RoleAssignment>> RoleAssignmentsOfAsync(Guid companyId, Guid userId, CancellationToken cancellationToken) =>
        InCompanyAsync(companyId, (services, _) =>
            services.GetRequiredService<IRoleAssignmentRepository>().FindByUserIdAsync(userId, cancellationToken));

    public Task<AdminReach> ReachOfAsync(Guid companyId, Guid userId, CancellationToken cancellationToken) =>
        InCompanyAsync(companyId, (services, _) =>
            services.GetRequiredService<IAdminDirectory>().ReachOfAsync(userId, cancellationToken));

    private static IPermissionEvaluator Evaluator(IServiceProvider services) =>
        services.GetRequiredService<IPermissionEvaluator>();

    private Task<T> InCompanyAsync<T>(Guid companyId, Func<IServiceProvider, TcmsDbContext, Task<T>> work) =>
        InScopeAsync(context => context.EnterCompany(companyId), work);

    private async Task<T> InScopeAsync<T>(Action<CompanyContext> enter, Func<IServiceProvider, TcmsDbContext, Task<T>> work)
    {
        await using var scope = host.Services.CreateAsyncScope();
        enter(scope.ServiceProvider.GetRequiredService<CompanyContext>());
        return await work(scope.ServiceProvider, scope.ServiceProvider.GetRequiredService<TcmsDbContext>());
    }
}
