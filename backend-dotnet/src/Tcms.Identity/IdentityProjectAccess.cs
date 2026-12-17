using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Identity;

/// <summary>The Java <c>IdentityProjectAccess</c>: <see cref="IProjectAccess"/> answered by the permission evaluator.</summary>
internal sealed class IdentityProjectAccess(
    IPermissionEvaluator permissions, TcmsDbContext db, ICompanyContext companyContext) : IProjectAccess
{
    private const string ViewProject = "project:read";

    public Task<bool> CanViewAsync(Guid userId, Guid projectId, CancellationToken cancellationToken) =>
        CanDoAsync(userId, projectId, ViewProject, cancellationToken);

    public async Task<bool> CanDoAsync(Guid userId, Guid projectId, string permission, CancellationToken cancellationToken) =>
        (await permissions.EvaluateAsync(userId, projectId, cancellationToken)).Has(permission);

    public async Task<bool> CanDoInCompanyAsync(Guid userId, string permission, CancellationToken cancellationToken) =>
        (await permissions.EvaluateCompanyWideAsync(userId, cancellationToken)).Has(permission);

    public async Task<bool> CanDoOnAuthoredAsync(
        Guid userId, Guid projectId, string permission, Guid? authorId, CancellationToken cancellationToken) =>
        await permissions.QualifierOfAsync(userId, projectId, permission, cancellationToken) switch
        {
            PermissionQualifier.All => true,
            PermissionQualifier.Own => authorId == userId,
            PermissionQualifier.PlanScope => throw new InvalidOperationException(
                $"'{permission}' is PLAN_SCOPE-qualified for this caller, so authorship does not decide it. Use "
                + "CanDoOnScopeAsync — see the roles spec's Artifacts table and V19."),
            _ => false,
        };

    public async Task<bool> CanDoOnScopeAsync(
        Guid userId, Guid projectId, string permission, bool rowIsPlanScoped, CancellationToken cancellationToken) =>
        await permissions.QualifierOfAsync(userId, projectId, permission, cancellationToken) switch
        {
            PermissionQualifier.All => true,
            PermissionQualifier.PlanScope => rowIsPlanScoped,
            PermissionQualifier.Own => throw new InvalidOperationException(
                $"'{permission}' is OWN-qualified for this caller, so row scope does not decide it. Use "
                + "CanDoOnAuthoredAsync — see roles spec §A5 and V12."),
            _ => false,
        };

    public async Task<IReadOnlyDictionary<Guid, string>> EffectiveProjectRoleNamesAsync(
        Guid userId, IReadOnlyCollection<Guid> projectIds, CancellationToken cancellationToken)
    {
        var companyId = companyContext.CompanyId ?? throw new CompanyContextMissingException();
        Guid[] users = [userId];
        var named = await db.ProjectRoleNamesAsync(companyId, users, cancellationToken);
        var inherited = await db.InheritedRoleNamesAsync(companyId, users, cancellationToken);
        return EffectiveRoleNames.Of(named, inherited).ForPerson(userId, projectIds);
    }
}
