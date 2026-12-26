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
/// <para>Scoped, and memoizes per DI scope — the Java memoized per transaction. Both the answers and the terms no project
/// changes (the account and SYSTEM term, the company gate, the COMPANY term, the inherited project roles, a token's role)
/// are remembered, so a write inside the scope is seen only after <see cref="ForgetMemoizedAnswers"/>.</para>
/// <para>A single project question is a batch of one, so the batch and the single answer cannot differ. A batch costs a
/// fixed number of statements, however many projects or people it names.</para>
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
    private static readonly ILookup<(Guid UserId, Guid ProjectId), ProjectHeldPermissionRow> NoGrants =
        Array.Empty<ProjectHeldPermissionRow>().ToLookup(row => (row.UserId, row.ProjectId));

    private readonly Dictionary<MemoKey, PermissionSet> memo = [];

    /// <summary>Gate 1 and the SYSTEM term's rows; null is an account that is not ACTIVE.</summary>
    private readonly Dictionary<AccountKey, IReadOnlyList<HeldPermissionRow>?> accounts = [];

    /// <summary>The rows of an open company gate; null is a suspended company or no ACTIVE membership.</summary>
    private readonly Dictionary<AccountKey, MemberTerms?> members = [];

    private readonly Dictionary<CompanyKey, bool> activeCompanies = [];
    private readonly Dictionary<CompanyKey, IReadOnlyList<HeldPermissionRow>> tokenRoles = [];

    public async Task<PermissionSet> EvaluateAsync(Guid userId, Guid projectId, CancellationToken cancellationToken)
    {
        RequireProject(projectId);
        var companyId = RequireCompany();
        var key = OnProject(companyId, userId, projectId);
        if (!memo.ContainsKey(key))
        {
            await ResolveAsync(companyId, [userId], [projectId], cancellationToken);
        }

        return memo[key];
    }

    public async Task<IReadOnlyDictionary<Guid, PermissionSet>> EvaluateEachProjectAsync(
        Guid userId, IReadOnlyCollection<Guid> projectIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(projectIds);
        Guid[] asked = [.. projectIds.Distinct()];
        Array.ForEach(asked, RequireProject);
        var companyId = RequireCompany();
        Guid[] unknown = [.. asked.Where(projectId => !memo.ContainsKey(OnProject(companyId, userId, projectId)))];
        if (unknown.Length > 0)
        {
            await ResolveAsync(companyId, [userId], unknown, cancellationToken);
        }

        return asked.ToDictionary(projectId => projectId, projectId => memo[OnProject(companyId, userId, projectId)]);
    }

    public async Task<IReadOnlyDictionary<Guid, PermissionSet>> EvaluateEachUserAsync(
        IReadOnlyCollection<Guid> userIds, Guid projectId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(userIds);
        RequireProject(projectId);
        Guid[] asked = [.. userIds.Distinct()];
        var companyId = RequireCompany();
        Guid[] unknown = [.. asked.Where(userId => !memo.ContainsKey(OnProject(companyId, userId, projectId)))];
        if (unknown.Length > 0)
        {
            await ResolveAsync(companyId, unknown, [projectId], cancellationToken);
        }

        return asked.ToDictionary(userId => userId, userId => memo[OnProject(companyId, userId, projectId)]);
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
            async () =>
            {
                await LoadAccountsAsync([userId], cancellationToken);
                return accounts[Account(userId)] is { } system
                    ? PermissionSet.Of(catalogue, await CappedToTokenAsync(Merged(system), cancellationToken))
                    : PermissionSet.Empty(catalogue);
            });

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

    public void ForgetMemoizedAnswers()
    {
        memo.Clear();
        accounts.Clear();
        members.Clear();
        activeCompanies.Clear();
        tokenRoles.Clear();
    }

    private static void RequireProject(Guid projectId)
    {
        if (projectId == Guid.Empty)
        {
            throw new ArgumentException(
                "projectId must not be empty. Call EvaluateCompanyWideAsync(userId) for a company-level decision — an empty "
                + "id here would silently answer a different question than the caller asked.",
                nameof(projectId));
        }
    }

    private Guid RequireCompany() => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    private MemoKey OnProject(Guid companyId, Guid userId, Guid projectId) =>
        new(MemoScope.Project, companyId, userId, projectId, tokenContext.Token);

    private AccountKey Account(Guid userId) => new(companyContext.CompanyId, userId, tokenContext.Token);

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

    /// <summary>
    /// Memoizes the answer of every user on every project given. What depends on the project — that it exists, and the
    /// grants naming it — is read once for all of them.
    /// </summary>
    private async Task ResolveAsync(
        Guid companyId, IReadOnlyList<Guid> userIds, IReadOnlyList<Guid> projectIds, CancellationToken cancellationToken)
    {
        var existing = await ReachableProjectsAsync(projectIds, cancellationToken);
        var named = existing.Count == 0
            ? NoGrants
            : await NamedGrantsAsync(companyId, userIds, existing, cancellationToken);
        foreach (var userId in userIds)
        {
            foreach (var projectId in projectIds)
            {
                memo[OnProject(companyId, userId, projectId)] = !existing.Contains(projectId)
                    ? PermissionSet.Empty(catalogue)
                    : userId == ServerAgentAccount.UserId
                        ? await ResolveServerAgentAsync(companyId, userId, projectId, cancellationToken)
                        : await ResolveOnProjectAsync(userId, named[(userId, projectId)], cancellationToken);
            }
        }
    }

    /// <summary>Those of <paramref name="projectIds"/> the request's token is not pinned away from, in the scope's company.</summary>
    private async Task<IReadOnlySet<Guid>> ReachableProjectsAsync(
        IReadOnlyList<Guid> projectIds, CancellationToken cancellationToken)
    {
        var pinned = tokenContext.Token?.ProjectId;
        Guid[] asked = [.. projectIds.Where(projectId => pinned is null || pinned == projectId)];
        return asked.Length == 0
            ? new HashSet<Guid>()
            : await db.Set<ProjectEntity>()
                .Where(project => asked.Contains(project.Id))
                .Select(project => project.Id)
                .ToHashSetAsync(cancellationToken);
    }

    /// <summary>
    /// The grants naming a project that reach the users whose company gate is open. A grant of a role that confers nothing
    /// is a row too: it still replaces the inherited role.
    /// </summary>
    private async Task<ILookup<(Guid UserId, Guid ProjectId), ProjectHeldPermissionRow>> NamedGrantsAsync(
        Guid companyId, IReadOnlyList<Guid> userIds, IReadOnlySet<Guid> projectIds, CancellationToken cancellationToken)
    {
        Guid[] people = [.. userIds.Where(userId => userId != ServerAgentAccount.UserId)];
        await LoadAccountsAsync(people, cancellationToken);
        Guid[] active = [.. people.Where(userId => accounts[Account(userId)] is not null)];
        await LoadMembersAsync(companyId, active, cancellationToken);
        Guid[] open = [.. active.Where(userId => members[Account(userId)] is not null)];
        List<ProjectHeldPermissionRow> rows = open.Length == 0
            ? []
            : await db.ProjectScopedHeldPermissionsAsync(companyId, open, projectIds, cancellationToken);
        return rows.ToLookup(row => (row.UserId, row.ProjectId));
    }

    private async Task<PermissionSet> ResolveOnProjectAsync(
        Guid userId, IEnumerable<ProjectHeldPermissionRow> named, CancellationToken cancellationToken)
    {
        if (accounts[Account(userId)] is not { } system)
        {
            return PermissionSet.Empty(catalogue);
        }

        var held = Merged(system);
        if (members[Account(userId)] is { } member)
        {
            Merge(held, member.CompanyWide);
            var grants = named.ToList();
            Merge(held, grants.Count == 0 ? member.Inherited : grants.SelectMany(grant => grant.Held()));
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

        return PermissionSet.Of(catalogue, Merged(await TokenRoleAsync(token, cancellationToken)));
    }

    private async Task<PermissionSet> ResolveCompanyWideAsync(Guid companyId, Guid userId, CancellationToken cancellationToken)
    {
        await LoadAccountsAsync([userId], cancellationToken);
        if (accounts[Account(userId)] is not { } system)
        {
            return PermissionSet.Empty(catalogue);
        }

        var held = Merged(system);
        await LoadMembersAsync(companyId, [userId], cancellationToken);
        if (members[Account(userId)] is { } member)
        {
            Merge(held, member.CompanyWide);
        }

        return PermissionSet.Of(catalogue, await CappedToTokenAsync(held, cancellationToken));
    }

    /// <summary>Gate 1 and the SYSTEM term, for those of <paramref name="userIds"/> not read yet in this scope.</summary>
    private async Task LoadAccountsAsync(IReadOnlyList<Guid> userIds, CancellationToken cancellationToken)
    {
        Guid[] unread = [.. userIds.Where(userId => !accounts.ContainsKey(Account(userId)))];
        if (unread.Length == 0)
        {
            return;
        }

        var active = await db.Set<AppUser>()
            .Where(user => unread.Contains(user.Id) && user.Status == UserStatus.Active)
            .Select(user => user.Id)
            .ToHashSetAsync(cancellationToken);
        List<UserHeldPermissionRow> rows = active.Count == 0
            ? []
            : await db.SystemHeldPermissionsAsync(active, cancellationToken);
        var system = rows.ToLookup(row => row.UserId, row => row.Held());
        foreach (var userId in unread)
        {
            accounts[Account(userId)] = active.Contains(userId) ? [.. system[userId]] : null;
        }
    }

    /// <summary>
    /// Gate 2, then the COMPANY term and the inherited project roles, for those of <paramref name="userIds"/> not read yet
    /// in this scope. The status column enforces nothing on its own, so a suspended company is refused here.
    /// </summary>
    private async Task LoadMembersAsync(Guid companyId, IReadOnlyList<Guid> userIds, CancellationToken cancellationToken)
    {
        Guid[] unread = [.. userIds.Where(userId => !members.ContainsKey(Account(userId)))];
        if (unread.Length == 0)
        {
            return;
        }

        var present = await CompanyActiveAsync(companyId, cancellationToken)
            ? await db.Set<CompanyMembership>()
                .Where(membership => membership.CompanyId == companyId
                                     && unread.Contains(membership.UserId)
                                     && membership.Status == MembershipStatus.Active)
                .Select(membership => membership.UserId)
                .ToHashSetAsync(cancellationToken)
            : [];
        List<UserHeldPermissionRow> rows = present.Count == 0
            ? []
            : await db.CompanyWideHeldPermissionsAsync(companyId, present, cancellationToken);
        var wide = rows.ToLookup(row => (row.UserId, row.Scope), row => row.Held());
        foreach (var userId in unread)
        {
            members[Account(userId)] = present.Contains(userId)
                ? new MemberTerms([.. wide[(userId, RoleScope.Company)]], [.. wide[(userId, RoleScope.Project)]])
                : null;
        }
    }

    private async Task<bool> CompanyActiveAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var key = new CompanyKey(companyId, tokenContext.Token);
        if (!activeCompanies.TryGetValue(key, out var active))
        {
            active = await db.Set<Company>().AnyAsync(
                company => company.Id == companyId && company.Status == CompanyStatus.Active, cancellationToken);
            activeCompanies[key] = active;
        }

        return active;
    }

    private async Task<IReadOnlyList<HeldPermissionRow>> TokenRoleAsync(
        ApiTokenPrincipal token, CancellationToken cancellationToken)
    {
        var key = new CompanyKey(companyContext.CompanyId, token);
        if (!tokenRoles.TryGetValue(key, out var rows))
        {
            rows = await db.RoleHeldPermissionsAsync(token.RoleId, cancellationToken);
            tokenRoles[key] = rows;
        }

        return rows;
    }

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

        var roleGrant = Merged(await TokenRoleAsync(token, cancellationToken));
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

    /// <summary>A map of the caller's own over remembered rows, which no answer may change.</summary>
    private static Dictionary<string, PermissionQualifier> Merged(IEnumerable<HeldPermissionRow> rows)
    {
        var held = new Dictionary<string, PermissionQualifier>(StringComparer.Ordinal);
        Merge(held, rows);
        return held;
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

    private readonly record struct AccountKey(Guid? CompanyId, Guid UserId, ApiTokenPrincipal? Token);

    private readonly record struct CompanyKey(Guid? CompanyId, ApiTokenPrincipal? Token);

    private sealed record MemberTerms(
        IReadOnlyList<HeldPermissionRow> CompanyWide, IReadOnlyList<HeldPermissionRow> Inherited);
}
