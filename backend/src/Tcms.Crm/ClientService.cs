using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using ClientEntity = Tcms.Crm.Persistence.Client;
using ClientView = Tcms.Http.Contract.Client;
using ContactEntity = Tcms.Crm.Persistence.ClientContact;
using ContactView = Tcms.Http.Contract.ClientContact;
using ProjectEntity = Tcms.Project.Persistence.Project;

namespace Tcms.Crm;

/// <summary>
/// Clients and their contacts — the company-scope half of the Java <c>ClientService</c>. Every operation costs its key first, then
/// resolves its target, then judges the body, so a caller without the key learns nothing about either.
/// </summary>
internal sealed class ClientService(
    TcmsDbContext db,
    IProjectAccess access,
    IPeopleDirectory people,
    ICompanyContext companyContext,
    TimeProvider time,
    IIdGenerator ids) : IClientService
{
    private const string Read = "client:read";
    private const string CreateKey = "client:create";
    private const string Edit = "client:edit";
    private const string DeleteKey = "client:delete";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    /// <param name="status">The one status to list, or null for every client.</param>
    public async Task<CrmOutcome<IReadOnlyList<ClientView>>> ListAsync(
        Guid userId, string? status, Guid? accountManagerId, CancellationToken cancellationToken)
    {
        if (!await HoldsAsync(userId, Read, cancellationToken))
        {
            return new CrmOutcome<IReadOnlyList<ClientView>>.Forbidden();
        }

        var query = db.Set<ClientEntity>().AsNoTracking();
        if (status is not null)
        {
            query = query.Where(client => client.Status == status);
        }

        if (accountManagerId is { } managerId)
        {
            query = query.Where(client => client.AccountManagerId == managerId);
        }

        var rows = await query.OrderBy(client => client.Name).ThenBy(client => client.Id).ToListAsync(cancellationToken);
        return new CrmOutcome<IReadOnlyList<ClientView>>.Written(await ViewsAsync(rows, cancellationToken));
    }

    /// <summary>The client, its contacts and its projects, which the client page renders together.</summary>
    public async Task<CrmOutcome<ClientDetail>> ReadAsync(Guid userId, Guid clientId, CancellationToken cancellationToken)
    {
        if (!await HoldsAsync(userId, Read, cancellationToken))
        {
            return new CrmOutcome<ClientDetail>.Forbidden();
        }

        if (await db.Set<ClientEntity>().AsNoTracking()
                .FirstOrDefaultAsync(client => client.Id == clientId, cancellationToken) is not { } row)
        {
            return new CrmOutcome<ClientDetail>.Missing();
        }

        var contacts = await db.Set<ContactEntity>().AsNoTracking()
            .Where(contact => contact.ClientId == clientId)
            .OrderBy(contact => contact.Name).ThenBy(contact => contact.Id)
            .ToListAsync(cancellationToken);
        var projects = await db.Set<ProjectEntity>().AsNoTracking()
            .Where(project => project.ClientId == clientId)
            .OrderBy(project => project.Name).ThenBy(project => project.Id)
            .ToListAsync(cancellationToken);
        return new CrmOutcome<ClientDetail>.Written(new ClientDetail(
            await ViewAsync(row, cancellationToken),
            [.. contacts.Select(ClientViews.Of)],
            [.. projects.Select(project => new ClientProject(project.IsArchived, project.Id, project.Key, project.Name))]));
    }

    public async Task<CrmOutcome<ClientView>> CreateAsync(Guid userId, ClientBody body, CancellationToken cancellationToken)
    {
        using var activity = CrmTelemetry.Source.StartActivity(CrmTelemetry.ClientCreateSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, CompanyId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        var outcome = await CreateGatedAsync(userId, body, cancellationToken);
        activity?.SetTag(TelemetryAttributes.Outcome, outcome switch
        {
            CrmOutcome<ClientView>.Written => "created",
            CrmOutcome<ClientView>.Invalid => "invalid",
            CrmOutcome<ClientView>.Forbidden => "forbidden",
            _ => throw new UnreachableException($"A create answered {outcome.GetType().Name}."),
        });
        return outcome;
    }

    /// <summary>A full replacement of the form's fields.</summary>
    public async Task<CrmOutcome<ClientView>> UpdateAsync(
        Guid userId, Guid clientId, ClientBody body, CancellationToken cancellationToken)
    {
        if (!await HoldsAsync(userId, Edit, cancellationToken))
        {
            return new CrmOutcome<ClientView>.Forbidden();
        }

        if (await FindAsync(clientId, cancellationToken) is not { } row)
        {
            return new CrmOutcome<ClientView>.Missing();
        }

        if (await RefusalAsync(body, cancellationToken) is { } refusal)
        {
            return refusal;
        }

        row.Apply(ClientEdit.Of(body, body.Name!), time.GetUtcNow());
        return await db.TrySaveAsync(cancellationToken)
            ? new CrmOutcome<ClientView>.Written(await ViewAsync(row, cancellationToken))
            : new CrmOutcome<ClientView>.Stale("client");
    }

    /// <summary>
    /// Refused while a project names the client, archived projects included (018 D-k): detaching them on the way past would leave
    /// live work with no customer. The contacts go with the client, by the database's cascade.
    /// </summary>
    public async Task<CrmOutcome<Guid>> DeleteAsync(Guid userId, Guid clientId, CancellationToken cancellationToken)
    {
        if (!await HoldsAsync(userId, DeleteKey, cancellationToken))
        {
            return new CrmOutcome<Guid>.Forbidden();
        }

        if (await FindAsync(clientId, cancellationToken) is not { } row)
        {
            return new CrmOutcome<Guid>.Missing();
        }

        var naming = await db.Set<ProjectEntity>().LongCountAsync(project => project.ClientId == clientId, cancellationToken);
        if (naming > 0)
        {
            return new CrmOutcome<Guid>.Conflict(
                "The client still has projects",
                $"{naming}{(naming == 1 ? " project names" : " projects name")} this client. Detach them first, or archive the "
                + "client instead — deleting it would leave that work with no customer.");
        }

        db.Remove(row);
        return await db.TrySaveAsync(cancellationToken) ? new CrmOutcome<Guid>.Removed() : new CrmOutcome<Guid>.Stale("client");
    }

    /// <summary>A row of contact information and nothing else: no user, membership, invitation or credential.</summary>
    public async Task<CrmOutcome<ContactView>> AddContactAsync(
        Guid userId, Guid clientId, ClientContactBody body, CancellationToken cancellationToken)
    {
        if (!await HoldsAsync(userId, Edit, cancellationToken))
        {
            return new CrmOutcome<ContactView>.Forbidden();
        }

        if (!await db.Set<ClientEntity>().AnyAsync(client => client.Id == clientId, cancellationToken))
        {
            return new CrmOutcome<ContactView>.Missing();
        }

        if (string.IsNullOrWhiteSpace(body.Name))
        {
            return NamelessContact();
        }

        var contact = ContactEntity.Create(ids.NewId(), CompanyId, clientId, ContactEdit.Of(body, body.Name), time.GetUtcNow());
        db.Add(contact);
        await db.SaveChangesAsync(cancellationToken);
        return new CrmOutcome<ContactView>.Written(ClientViews.Of(contact));
    }

    public async Task<CrmOutcome<ContactView>> UpdateContactAsync(
        Guid userId, Guid clientId, Guid contactId, ClientContactBody body, CancellationToken cancellationToken)
    {
        if (!await HoldsAsync(userId, Edit, cancellationToken))
        {
            return new CrmOutcome<ContactView>.Forbidden();
        }

        if (await FindContactAsync(clientId, contactId, cancellationToken) is not { } contact)
        {
            return new CrmOutcome<ContactView>.Missing();
        }

        if (string.IsNullOrWhiteSpace(body.Name))
        {
            return NamelessContact();
        }

        contact.Apply(ContactEdit.Of(body, body.Name), time.GetUtcNow());
        return await db.TrySaveAsync(cancellationToken)
            ? new CrmOutcome<ContactView>.Written(ClientViews.Of(contact))
            : new CrmOutcome<ContactView>.Stale("contact");
    }

    public async Task<CrmOutcome<Guid>> RemoveContactAsync(
        Guid userId, Guid clientId, Guid contactId, CancellationToken cancellationToken)
    {
        if (!await HoldsAsync(userId, Edit, cancellationToken))
        {
            return new CrmOutcome<Guid>.Forbidden();
        }

        if (await FindContactAsync(clientId, contactId, cancellationToken) is not { } contact)
        {
            return new CrmOutcome<Guid>.Missing();
        }

        db.Remove(contact);
        return await db.TrySaveAsync(cancellationToken) ? new CrmOutcome<Guid>.Removed() : new CrmOutcome<Guid>.Stale("contact");
    }

    private static CrmOutcome<ContactView>.Invalid NamelessContact() => new("name", "A contact needs a name.");

    private async Task<CrmOutcome<ClientView>> CreateGatedAsync(Guid userId, ClientBody body, CancellationToken cancellationToken)
    {
        if (!await HoldsAsync(userId, CreateKey, cancellationToken))
        {
            return new CrmOutcome<ClientView>.Forbidden();
        }

        if (await RefusalAsync(body, cancellationToken) is { } refusal)
        {
            return refusal;
        }

        var client = ClientEntity.Create(ids.NewId(), CompanyId, ClientEdit.Of(body, body.Name!), time.GetUtcNow());
        db.Add(client);
        await db.SaveChangesAsync(cancellationToken);
        return new CrmOutcome<ClientView>.Written(await ViewAsync(client, cancellationToken));
    }

    /// <summary>
    /// The first thing wrong with a client body, or null. An account manager who is no member is a 400 on that field rather than a
    /// 404, which would be an oracle for user ids in another tenancy.
    /// </summary>
    private async Task<CrmOutcome<ClientView>.Invalid?> RefusalAsync(ClientBody body, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(body.Name))
        {
            return new("name", "A client needs a name.");
        }

        if (body.AccountManagerId is { } managerId
            && !(await people.MembersOfAsync(CompanyId, cancellationToken)).Any(member => member.Id == managerId))
        {
            return new("accountManagerId", "That person is not a member of this company.");
        }

        return null;
    }

    private Task<bool> HoldsAsync(Guid userId, string permission, CancellationToken cancellationToken) =>
        access.CanDoInCompanyAsync(userId, permission, cancellationToken);

    private Task<ClientEntity?> FindAsync(Guid clientId, CancellationToken cancellationToken) =>
        db.Set<ClientEntity>().FirstOrDefaultAsync(client => client.Id == clientId, cancellationToken);

    /// <summary>
    /// The contact, only if it belongs to the client the path names: RLS keeps another company's out, and nothing but this keeps one
    /// client's path from writing another's contact.
    /// </summary>
    private Task<ContactEntity?> FindContactAsync(Guid clientId, Guid contactId, CancellationToken cancellationToken) =>
        db.Set<ContactEntity>().FirstOrDefaultAsync(
            contact => contact.Id == contactId && contact.ClientId == clientId, cancellationToken);

    private async Task<ClientView> ViewAsync(ClientEntity client, CancellationToken cancellationToken) =>
        (await ViewsAsync([client], cancellationToken))[0];

    /// <summary>The rows with their managers, project counts and contact counts, one query each however many rows there are.</summary>
    private async Task<IReadOnlyList<ClientView>> ViewsAsync(IReadOnlyList<ClientEntity> clients, CancellationToken cancellationToken)
    {
        if (clients.Count == 0)
        {
            return [];
        }

        Guid[] clientIds = [.. clients.Select(client => client.Id)];
        Guid[] managerIds = [.. clients.Select(client => client.AccountManagerId).OfType<Guid>().Distinct()];
        var managers = managerIds.Length == 0
            ? new Dictionary<Guid, UserRef>()
            : await people.ResolveAsync(CompanyId, managerIds, cancellationToken);
        var projects = await db.Set<ProjectEntity>()
            .Where(project => project.ClientId != null && clientIds.Contains(project.ClientId.Value))
            .GroupBy(project => project.ClientId!.Value)
            .Select(group => new { ClientId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.ClientId, row => row.Count, cancellationToken);
        var contacts = await db.Set<ContactEntity>()
            .Where(contact => clientIds.Contains(contact.ClientId))
            .GroupBy(contact => contact.ClientId)
            .Select(group => new { ClientId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.ClientId, row => row.Count, cancellationToken);
        return
        [
            .. clients.Select(client => ClientViews.Of(
                client,
                client.AccountManagerId is { } managerId ? managers.GetValueOrDefault(managerId) : null,
                projects.GetValueOrDefault(client.Id),
                contacts.GetValueOrDefault(client.Id))),
        ];
    }
}
