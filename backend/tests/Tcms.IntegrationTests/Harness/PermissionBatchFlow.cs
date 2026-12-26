using Microsoft.Extensions.DependencyInjection;
using Tcms.Identity;
using Tcms.Project;
using Tcms.Tenancy;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Asks the permission questions in batches and one at a time, as described sets so two answers compare by value. A batch
/// is one DI scope; every single answer gets a scope of its own, so nothing the batch remembers can answer it.
/// </summary>
public sealed class PermissionBatchFlow(TcmsAppFactory host)
{
    public Task<IReadOnlyDictionary<Guid, string>> EachProjectAsync(
        Guid companyId, ApiTokenPrincipal? token, Guid userId, IReadOnlyCollection<Guid> projectIds,
        CancellationToken cancellationToken) =>
        InScopeAsync(companyId, token, async services => Described(
            await Evaluator(services).EvaluateEachProjectAsync(userId, projectIds, cancellationToken)));

    public Task<IReadOnlyDictionary<Guid, string>> EachUserAsync(
        Guid companyId, ApiTokenPrincipal? token, IReadOnlyCollection<Guid> userIds, Guid projectId,
        CancellationToken cancellationToken) =>
        InScopeAsync(companyId, token, async services => Described(
            await Evaluator(services).EvaluateEachUserAsync(userIds, projectId, cancellationToken)));

    public async Task<IReadOnlyDictionary<Guid, string>> OneProjectAtATimeAsync(
        Guid companyId, ApiTokenPrincipal? token, Guid userId, IReadOnlyCollection<Guid> projectIds,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(projectIds);
        var answers = new Dictionary<Guid, string>();
        foreach (var projectId in projectIds)
        {
            answers[projectId] = await SingleAsync(companyId, token, userId, projectId, cancellationToken);
        }

        return answers;
    }

    public async Task<IReadOnlyDictionary<Guid, string>> OneUserAtATimeAsync(
        Guid companyId, ApiTokenPrincipal? token, IReadOnlyCollection<Guid> userIds, Guid projectId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(userIds);
        var answers = new Dictionary<Guid, string>();
        foreach (var userId in userIds)
        {
            answers[userId] = await SingleAsync(companyId, token, userId, projectId, cancellationToken);
        }

        return answers;
    }

    public Task<string> SingleAsync(
        Guid companyId, ApiTokenPrincipal? token, Guid userId, Guid projectId, CancellationToken cancellationToken) =>
        InScopeAsync(companyId, token, async services =>
            (await Evaluator(services).EvaluateAsync(userId, projectId, cancellationToken)).ToString());

    /// <summary>Which of the projects <see cref="IProjectAccess"/> says the user holds the key on, in a batch and one by one.</summary>
    public Task<(IReadOnlySet<Guid> Batch, IReadOnlyList<Guid> Single)> ProjectsWhereAsync(
        Guid companyId, Guid userId, IReadOnlyCollection<Guid> projectIds, string permission,
        CancellationToken cancellationToken) =>
        AccessBothWaysAsync(
            companyId,
            projectIds,
            access => access.ProjectsWhereCanDoAsync(userId, projectIds, permission, cancellationToken),
            (access, projectId) => access.CanDoAsync(userId, projectId, permission, cancellationToken));

    /// <summary>Which of the people <see cref="IProjectAccess"/> says hold the key on the project, in a batch and one by one.</summary>
    public Task<(IReadOnlySet<Guid> Batch, IReadOnlyList<Guid> Single)> UsersWhoAsync(
        Guid companyId, IReadOnlyCollection<Guid> userIds, Guid projectId, string permission,
        CancellationToken cancellationToken) =>
        AccessBothWaysAsync(
            companyId,
            userIds,
            access => access.UsersWhoCanDoAsync(userIds, projectId, permission, cancellationToken),
            (access, userId) => access.CanDoAsync(userId, projectId, permission, cancellationToken));

    /// <summary>One scope of <paramref name="companyId"/>, for a test whose subject is what the scope remembers.</summary>
    public Task<T> InOneScopeAsync<T>(Guid companyId, ApiTokenPrincipal? token, Func<IPermissionEvaluator, Task<T>> work) =>
        InScopeAsync(companyId, token, services => work(Evaluator(services)));

    private async Task<(IReadOnlySet<Guid> Batch, IReadOnlyList<Guid> Single)> AccessBothWaysAsync(
        Guid companyId,
        IReadOnlyCollection<Guid> ids,
        Func<IProjectAccess, Task<IReadOnlySet<Guid>>> batch,
        Func<IProjectAccess, Guid, Task<bool>> single)
    {
        var together = await InScopeAsync(companyId, null, services => batch(services.GetRequiredService<IProjectAccess>()));
        var one = new List<Guid>();
        foreach (var id in ids)
        {
            if (await InScopeAsync(companyId, null, services => single(services.GetRequiredService<IProjectAccess>(), id)))
            {
                one.Add(id);
            }
        }

        return (together, one);
    }

    private static IReadOnlyDictionary<Guid, string> Described(IReadOnlyDictionary<Guid, PermissionSet> answers) =>
        answers.ToDictionary(answer => answer.Key, answer => answer.Value.ToString());

    private static IPermissionEvaluator Evaluator(IServiceProvider services) =>
        services.GetRequiredService<IPermissionEvaluator>();

    private async Task<T> InScopeAsync<T>(Guid companyId, ApiTokenPrincipal? token, Func<IServiceProvider, Task<T>> work)
    {
        await using var scope = host.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(companyId);
        if (token is not null)
        {
            scope.ServiceProvider.GetRequiredService<TokenContext>().Enter(token);
        }

        return await work(scope.ServiceProvider);
    }
}
