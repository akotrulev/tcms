using Microsoft.EntityFrameworkCore;
using Tcms.Identity.Persistence;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using ProjectEntity = Tcms.Project.Persistence.Project;

namespace Tcms.Identity;

/// <summary>
/// The Java <c>PermissionEvaluator</c>: effective permissions are a union of terms behind three gates.
/// <list type="bullet">
/// <item>Gate 1, the account: a user who is not ACTIVE holds nothing anywhere, Instance Admin included.</item>
/// <item>The SYSTEM term (<c>instance_role_assignment</c>), which needs no company and survives a suspended company.</item>
/// <item>Gate 2, the company: an ACTIVE company and an ACTIVE membership in it, or no COMPANY or PROJECT term.</item>
/// <item>The COMPANY term: company-wide grants of COMPANY-scope roles, unioned and never overridden.</item>
/// <item>The PROJECT term: the grants naming the project if there are any, else the company-wide grants of PROJECT-scope
/// roles — the override replaces the inherited role, it does not union with it (roles spec §A1.1).</item>
/// </list>
/// A project that does not exist in the scope's company answers the empty set before any term is read.
/// </summary>
/// <remarks>
/// <para>Scoped, and memoizes per DI scope — the Java memoized per transaction. A grant written inside the scope is seen
/// by its next question only after <see cref="ForgetMemoizedAnswers"/>.</para>
/// <para>A request authenticated by an API token (<see cref="ITokenContext"/>) is capped to it: a token that names a
/// project is inert on every other one, and every answer is intersected with what the token's role confers, each
/// qualifier narrowed (<see cref="CappedToToken"/>). The token is in the memo key, because it is part of the answer.</para>
/// </remarks>
internal sealed class PermissionEvaluator(
    TcmsDbContext db,
    ICompanyContext companyContext,
    ITokenContext tokenContext,
    IPermissionCatalogue catalogue) : IPermissionEvaluator
{
    private readonly Dictionary<MemoKey, PermissionSet> memo = [];

    public Task<PermissionSet> EvaluateAsync(Guid userId, Guid projectId, CancellationToken cancellationToken)
    {
        if (projectId == Guid.Empty)
        {
            throw new ArgumentException(
                "projectId must not be empty. Call EvaluateCompanyWideAsync(userId) for a company-level decision — an empty "
                + "id here would silently answer a different question than the caller asked.",
                nameof(projectId));
        }

        var companyId = RequireCompany();
        return MemoizedAsync(
            new MemoKey(MemoScope.Project, companyId, userId, projectId, tokenContext.Token),
            () => ResolveOnProjectAsync(companyId, userId, projectId, cancellationToken));
    }

    public Task<PermissionSet> EvaluateCompanyWideAsync(Guid userId, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        return MemoizedAsync(
            new MemoKey(MemoScope.Company, companyId, userId, null, tokenContext.Token),
            () => ResolveCompanyWideAsync(companyId, userId, cancellationToken));
    }

    public Task<PermissionSet> EvaluateInstanceWideAsync(Guid userId, CancellationToken cancellationToken) =>
        MemoizedAsync(
            new MemoKey(MemoScope.System, null, userId, null, tokenContext.Token),
            async () => await SystemTermIfAccountActiveAsync(userId, cancellationToken) is { } held
                ? PermissionSet.Of(catalogue, await CappedToTokenAsync(held, cancellationToken))
                : PermissionSet.Empty(catalogue));

    public async Task<PermissionQualifier> QualifierOfAsync(
        Guid userId, Guid projectId, string permissionKey, CancellationToken cancellationToken)
    {
        if (projectId == Guid.Empty)
        {
            throw new ArgumentException(
                "projectId must not be empty. A qualifier is asked about a row, and every OWN-qualified permission is "
                + "project-scoped.",
                nameof(projectId));
        }

        return (await EvaluateAsync(userId, projectId, cancellationToken)).QualifierOf(permissionKey);
    }

    public void ForgetMemoizedAnswers() => memo.Clear();

    private Guid RequireCompany() => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    private async Task<PermissionSet> MemoizedAsync(MemoKey key, Func<Task<PermissionSet>> resolve)
    {
        if (memo.TryGetValue(key, out var remembered))
        {
            return remembered;
        }

        var resolved = await resolve();
        memo[key] = resolved;
        return resolved;
    }

    private async Task<PermissionSet> ResolveOnProjectAsync(
        Guid companyId, Guid userId, Guid projectId, CancellationToken cancellationToken)
    {
        if (tokenContext.Token is { ProjectId: { } pinned } && pinned != projectId)
        {
            return PermissionSet.Empty(catalogue);
        }

        if (!await db.Set<ProjectEntity>().AnyAsync(project => project.Id == projectId, cancellationToken))
        {
            return PermissionSet.Empty(catalogue);
        }

        if (userId == ServerAgentAccount.UserId)
        {
            return await ResolveServerAgentAsync(companyId, userId, projectId, cancellationToken);
        }

        if (await SystemTermIfAccountActiveAsync(userId, cancellationToken) is not { } held)
        {
            return PermissionSet.Empty(catalogue);
        }

        if (await CompanyGateOpenAsync(companyId, userId, cancellationToken))
        {
            Merge(held, await db.CompanyRoleHeldPermissionsAsync(companyId, userId, cancellationToken));
            Merge(held, await ProjectTermAsync(companyId, userId, projectId, cancellationToken));
        }

        return PermissionSet.Of(catalogue, await CappedToTokenAsync(held, cancellationToken));
    }

    /// <summary>
    /// The server agent (plan 039) has no grant and no membership: it holds what its token's role confers, on the one project
    /// its token names, while the company is active. Without that token it holds nothing.
    /// </summary>
    private async Task<PermissionSet> ResolveServerAgentAsync(
        Guid companyId, Guid userId, Guid projectId, CancellationToken cancellationToken)
    {
        if (tokenContext.Token is not { } token || token.OwnerId != userId || token.ProjectId != projectId
            || !await CompanyActiveAsync(companyId, cancellationToken))
        {
            return PermissionSet.Empty(catalogue);
        }

        var held = new Dictionary<string, PermissionQualifier>(StringComparer.Ordinal);
        Merge(held, await db.RoleHeldPermissionsAsync(token.RoleId, cancellationToken));
        return PermissionSet.Of(catalogue, held);
    }

    private async Task<List<HeldPermissionRow>> ProjectTermAsync(
        Guid companyId, Guid userId, Guid projectId, CancellationToken cancellationToken) =>
        await db.HasProjectScopedAssignmentAsync(companyId, userId, projectId, cancellationToken)
            ? await db.ProjectScopedHeldPermissionsAsync(companyId, userId, projectId, cancellationToken)
            : await db.InheritedProjectRoleHeldPermissionsAsync(companyId, userId, cancellationToken);

    private async Task<PermissionSet> ResolveCompanyWideAsync(Guid companyId, Guid userId, CancellationToken cancellationToken)
    {
        if (await SystemTermIfAccountActiveAsync(userId, cancellationToken) is not { } held)
        {
            return PermissionSet.Empty(catalogue);
        }

        if (await CompanyGateOpenAsync(companyId, userId, cancellationToken))
        {
            Merge(held, await db.CompanyRoleHeldPermissionsAsync(companyId, userId, cancellationToken));
        }

        return PermissionSet.Of(catalogue, await CappedToTokenAsync(held, cancellationToken));
    }

    /// <summary>Gate 1 and the SYSTEM term: null when the account is not ACTIVE, else what its SYSTEM grants hold.</summary>
    private async Task<Dictionary<string, PermissionQualifier>?> SystemTermIfAccountActiveAsync(
        Guid userId, CancellationToken cancellationToken)
    {
        if (!await db.Set<AppUser>().AnyAsync(
                user => user.Id == userId && user.Status == UserStatus.Active, cancellationToken))
        {
            return null;
        }

        var held = new Dictionary<string, PermissionQualifier>(StringComparer.Ordinal);
        Merge(held, await db.SystemHeldPermissionsAsync(userId, cancellationToken));
        return held;
    }

    /// <summary>Gate 2: the status column enforces nothing on its own, so a suspended company is refused here.</summary>
    private async Task<bool> CompanyGateOpenAsync(Guid companyId, Guid userId, CancellationToken cancellationToken) =>
        await CompanyActiveAsync(companyId, cancellationToken)
        && await db.Set<CompanyMembership>().AnyAsync(
            membership => membership.CompanyId == companyId
                          && membership.UserId == userId
                          && membership.Status == MembershipStatus.Active,
            cancellationToken);

    private Task<bool> CompanyActiveAsync(Guid companyId, CancellationToken cancellationToken) =>
        db.Set<Company>().AnyAsync(
            company => company.Id == companyId && company.Status == CompanyStatus.Active, cancellationToken);

    /// <summary>
    /// The Java <c>cappedToToken</c>: the one narrowing in this class. A key the token's role does not confer is dropped;
    /// a key it does is narrowed by the role's qualifier, so a token can exceed neither its role nor its owner.
    /// </summary>
    private async Task<IReadOnlyDictionary<string, PermissionQualifier>> CappedToTokenAsync(
        Dictionary<string, PermissionQualifier> held, CancellationToken cancellationToken)
    {
        if (tokenContext.Token is not { } token)
        {
            return held;
        }

        var roleGrant = new Dictionary<string, PermissionQualifier>(StringComparer.Ordinal);
        Merge(roleGrant, await db.RoleHeldPermissionsAsync(token.RoleId, cancellationToken));
        var capped = new Dictionary<string, PermissionQualifier>(StringComparer.Ordinal);
        foreach (var (key, qualifier) in held)
        {
            var narrowed = roleGrant.TryGetValue(key, out var bound) ? qualifier.NarrowedBy(bound) : PermissionQualifier.None;
            if (narrowed != PermissionQualifier.None)
            {
                capped[key] = narrowed;
            }
        }

        return capped;
    }

    private static void Merge(Dictionary<string, PermissionQualifier> held, IEnumerable<HeldPermissionRow> rows)
    {
        foreach (var row in rows)
        {
            var qualifier = PermissionQualifiers.OfStored(row.Qualifier);
            held[row.PermissionKey] = held.TryGetValue(row.PermissionKey, out var existing)
                ? existing.Strongest(qualifier)
                : qualifier;
        }
    }

    private enum MemoScope
    {
        Project,
        Company,
        System,
    }

    /// <summary>The company is in the key: a scope is one company, but the key must never be the reason it is safe.</summary>
    private readonly record struct MemoKey(
        MemoScope Scope, Guid? CompanyId, Guid UserId, Guid? ProjectId, ApiTokenPrincipal? Token);
}
