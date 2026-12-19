using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using BindingRow = Tcms.Integration.Persistence.TrackerBinding;
using IdentityRow = Tcms.Integration.Persistence.TrackerIdentity;
using View = Tcms.Http.Contract.TrackerBinding;

namespace Tcms.Integration.Tracker;

/// <summary>
/// A project's tracker bindings — the Java <c>TrackerBindingService</c>. Reads and writes both take <c>integration:manage</c>.
/// At most one binding is the default by the index; never none is this service's.
/// </summary>
internal sealed class TrackerBindingService(
    TcmsDbContext db,
    ProjectScope scope,
    OutboundUrlGuard guard,
    IProjectMemberDirectory members,
    ICompanyContext companyContext,
    TimeProvider time,
    IIdGenerator ids)
{
    public const string Manage = "integration:manage";

    private const string TargetIndex = "tracker_binding_target_idx";

    private const string NameTheProject = "Name the tracker project this maps to.";

    public async Task<GatedRead<IReadOnlyList<View>>> ListAsync(Guid userId, Guid projectId, CancellationToken cancellationToken)
    {
        var gate = await scope.CheckAsync(userId, projectId, Manage, cancellationToken);
        if (gate != ProjectScope.Gate.Allowed)
        {
            return new(gate);
        }

        var bindings = await OfProject(projectId).AsNoTracking().ToListAsync(cancellationToken);
        return new(gate, bindings.Select(ViewOf).ToList());
    }

    public async Task<GatedRead<View>> FindAsync(Guid userId, Guid projectId, Guid bindingId, CancellationToken cancellationToken)
    {
        var gate = await scope.CheckAsync(userId, projectId, Manage, cancellationToken);
        if (gate != ProjectScope.Gate.Allowed)
        {
            return new(gate);
        }

        var binding = await OfProject(projectId).AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == bindingId, cancellationToken);
        return new(gate, binding is null ? null : ViewOf(binding));
    }

    /// <summary>
    /// A name and a state per bound host for every project member. The one read of other people's connections, and it selects
    /// only what decides a state: no hint, account, expiry or error leaves it.
    /// </summary>
    public async Task<GatedRead<IReadOnlyList<TrackerConnectedMember>>> ConnectedMembersAsync(
        Guid userId, Guid projectId, CancellationToken cancellationToken)
    {
        var gate = await scope.CheckAsync(userId, projectId, Manage, cancellationToken);
        if (gate != ProjectScope.Gate.Allowed)
        {
            return new(gate);
        }

        var hosts = (await OfProject(projectId).AsNoTracking()
                .Select(binding => new { binding.Provider, binding.BaseUrl })
                .ToListAsync(cancellationToken))
            .Distinct()
            .ToList();
        var people = await members.MembersOfAsync(projectId, cancellationToken);
        var userIds = people.Select(person => person.Id).ToArray();
        var addresses = hosts.Select(host => host.BaseUrl).ToArray();
        var identities = (await db.Set<IdentityRow>().AsNoTracking()
                .Where(identity => userIds.Contains(identity.UserId) && addresses.Contains(identity.BaseUrl))
                .Select(identity => new
                {
                    identity.UserId,
                    identity.Provider,
                    identity.BaseUrl,
                    identity.Enabled,
                    identity.LastError,
                    identity.ExpiresAt,
                })
                .ToListAsync(cancellationToken))
            .ToDictionary(identity => (identity.UserId, identity.Provider, identity.BaseUrl));
        var now = time.GetUtcNow();

        var rows = people.Select(person => new TrackerConnectedMember(
                hosts.Select(host => new Hosts(
                        host.BaseUrl,
                        ContractEnum.Parse<TrackerProvider>(host.Provider),
                        !identities.TryGetValue((person.Id, host.Provider, host.BaseUrl), out var identity)
                            ? TrackerConnectionState.NOT_CONNECTED
                            : IdentityRow.NeedsAttention(identity.Enabled, identity.LastError, identity.ExpiresAt, now)
                                ? TrackerConnectionState.NEEDS_ATTENTION
                                : TrackerConnectionState.CONNECTED))
                    .ToList(),
                person))
            .ToList();
        return new(gate, rows);
    }

    public async Task<TrackerBindingWrite> CreateAsync(
        Guid userId, Guid projectId, TrackerBindingBody body, CancellationToken cancellationToken)
    {
        if (await RefusalAsync(userId, projectId, cancellationToken) is { } refused)
        {
            return refused;
        }

        var provider = TrackerProviders.Parse(body.Provider);
        var baseUrl = TrackerHost.Normalise(body.BaseUrl);
        var externalProject = body.ExternalProject?.Trim() ?? string.Empty;
        var errors = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        if (provider is null)
        {
            errors["provider"] = [TrackerProviders.Choose];
        }

        if (externalProject.Length == 0)
        {
            errors["externalProject"] = [NameTheProject];
        }

        if (await BaseUrlErrorAsync(baseUrl, cancellationToken) is { } refusedUrl)
        {
            errors["baseUrl"] = [refusedUrl];
        }

        if (provider is null || errors.Count > 0)
        {
            return new TrackerBindingWrite.Invalid(errors);
        }

        var providerName = provider.Value.ToString();
        var taken = await db.Set<BindingRow>().AnyAsync(
            binding => binding.ProjectId == projectId && binding.Provider == providerName && binding.BaseUrl == baseUrl
                && binding.ExternalProject == externalProject,
            cancellationToken);
        if (taken)
        {
            return new TrackerBindingWrite.Duplicate();
        }

        var now = time.GetUtcNow();
        return await SaveAsync(
            async () =>
            {
                var first = !await db.Set<BindingRow>()
                    .AnyAsync(binding => binding.ProjectId == projectId && binding.IsDefault, cancellationToken);
                var isDefault = first || body.IsDefault == true;
                if (isDefault && !first)
                {
                    await DemoteDefaultAsync(projectId, now, cancellationToken);
                }

                var created = BindingRow.Create(
                    ids.NewId(),
                    companyContext.CompanyId ?? throw new CompanyContextMissingException(),
                    projectId,
                    providerName,
                    baseUrl,
                    externalProject,
                    BindingConfig.Write(body.Config),
                    isDefault,
                    body.Enabled != false,
                    userId,
                    now);
                db.Add(created);
                await db.SaveChangesAsync(cancellationToken);
                return new TrackerBindingWrite.Saved(ViewOf(created), true);
            },
            cancellationToken);
    }

    /// <param name="expectedVersion">The <c>lockVersion</c> the client read, or null for last-write-wins.</param>
    public async Task<TrackerBindingWrite> UpdateAsync(
        Guid userId,
        Guid projectId,
        Guid bindingId,
        long? expectedVersion,
        TrackerBindingPatchBody patch,
        CancellationToken cancellationToken)
    {
        if (await RefusalAsync(userId, projectId, cancellationToken) is { } refused)
        {
            return refused;
        }

        if (await OfProject(projectId).FirstOrDefaultAsync(row => row.Id == bindingId, cancellationToken) is not { } binding)
        {
            return new TrackerBindingWrite.NotFound();
        }

        if (expectedVersion is { } expected && expected != binding.LockVersion)
        {
            return new TrackerBindingWrite.Stale();
        }

        var errors = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        var externalProject = patch.ExternalProject?.Trim();
        if (externalProject is { Length: 0 })
        {
            errors["externalProject"] = [NameTheProject];
        }

        if (patch.IsDefault == false && binding.IsDefault)
        {
            errors["isDefault"] = ["Make another binding the default instead — a project always has one."];
        }

        if (errors.Count > 0)
        {
            return new TrackerBindingWrite.Invalid(errors);
        }

        var now = time.GetUtcNow();
        return await SaveAsync(
            async () =>
            {
                if (patch.IsDefault == true && !binding.IsDefault)
                {
                    await DemoteDefaultAsync(projectId, now, cancellationToken);
                }

                binding.Apply(
                    externalProject,
                    patch.Config is null ? null : BindingConfig.Write(patch.Config),
                    patch.IsDefault,
                    patch.Enabled,
                    userId,
                    now);
                await db.SaveChangesAsync(cancellationToken);
                return new TrackerBindingWrite.Saved(ViewOf(binding), false);
            },
            cancellationToken);
    }

    /// <summary>Deleting the default promotes the oldest remaining binding.</summary>
    public async Task<TrackerBindingWrite> DeleteAsync(
        Guid userId, Guid projectId, Guid bindingId, CancellationToken cancellationToken)
    {
        if (await RefusalAsync(userId, projectId, cancellationToken) is { } refused)
        {
            return refused;
        }

        if (await OfProject(projectId).FirstOrDefaultAsync(row => row.Id == bindingId, cancellationToken) is not { } binding)
        {
            return new TrackerBindingWrite.NotFound();
        }

        return await SaveAsync(
            async () =>
            {
                db.Remove(binding);
                await db.SaveChangesAsync(cancellationToken);
                if (binding.IsDefault
                    && await OfProject(projectId).FirstOrDefaultAsync(cancellationToken) is { } promoted)
                {
                    promoted.SetDefault(true, time.GetUtcNow());
                    await db.SaveChangesAsync(cancellationToken);
                }

                return new TrackerBindingWrite.Deleted();
            },
            cancellationToken);
    }

    private async Task<string?> BaseUrlErrorAsync(string baseUrl, CancellationToken cancellationToken)
    {
        if (baseUrl.Length == 0)
        {
            return "Give the tracker's address.";
        }

        return await guard.CheckAsync(baseUrl, cancellationToken) switch
        {
            OutboundUrlGuard.Verdict.NotHttps => "The address must start with https://.",
            OutboundUrlGuard.Verdict.Malformed => "That is not a valid address.",
            OutboundUrlGuard.Verdict.Unresolvable => "That address does not resolve to a server.",
            OutboundUrlGuard.Verdict.PrivateDestination =>
                "This instance will not connect to a private address. An operator can allow it with "
                + "Tcms:Integration:Outbound:AllowPrivateHosts.",
            _ => null,
        };
    }

    private static View ViewOf(BindingRow binding) => new(
        binding.BaseUrl,
        JsonSerializer.Deserialize<JsonElement>(binding.Config),
        Instant.Of(binding.CreatedAt),
        binding.Enabled,
        binding.ExternalProject,
        binding.Id,
        binding.IsDefault,
        binding.LockVersion,
        binding.ProjectId,
        ContractEnum.Parse<TrackerProvider>(binding.Provider),
        Instant.Of(binding.UpdatedAt));

    /// <summary>The default first, then the oldest; the id breaks a tie on the same instant.</summary>
    private IQueryable<BindingRow> OfProject(Guid projectId) =>
        db.Set<BindingRow>()
            .Where(binding => binding.ProjectId == projectId)
            .OrderByDescending(binding => binding.IsDefault).ThenBy(binding => binding.CreatedAt).ThenBy(binding => binding.Id);

    private async Task<TrackerBindingWrite?> RefusalAsync(Guid userId, Guid projectId, CancellationToken cancellationToken) =>
        await scope.CheckAsync(userId, projectId, Manage, cancellationToken) switch
        {
            ProjectScope.Gate.Unreachable => new TrackerBindingWrite.NotFound(),
            ProjectScope.Gate.Denied => new TrackerBindingWrite.Forbidden(),
            _ => null,
        };

    /// <summary>Saved before the next default is written: two defaults at once would meet <c>tracker_binding_default_idx</c>.</summary>
    private async Task DemoteDefaultAsync(Guid projectId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (await OfProject(projectId).FirstOrDefaultAsync(binding => binding.IsDefault, cancellationToken) is { } current)
        {
            current.SetDefault(false, now);
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    /// <summary>One transaction, with the two races a lead can lose answered as what they are.</summary>
    private async Task<TrackerBindingWrite> SaveAsync(
        Func<Task<TrackerBindingWrite>> write, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var outcome = await write();
            await transaction.CommitAsync(cancellationToken);
            return outcome;
        }
        catch (DbUpdateConcurrencyException)
        {
            return new TrackerBindingWrite.Stale();
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: TargetIndex })
        {
            return new TrackerBindingWrite.Duplicate();
        }
    }
}
