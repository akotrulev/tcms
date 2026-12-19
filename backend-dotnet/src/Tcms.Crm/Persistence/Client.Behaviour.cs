namespace Tcms.Crm.Persistence;

/// <summary>The Java <c>Client</c>'s factory and its one mutator.</summary>
public sealed partial class Client
{
    /// <param name="companyId">The open company, never a request value.</param>
    internal static Client Create(Guid id, Guid companyId, ClientEdit edit, DateTimeOffset now)
    {
        var client = new Client { Id = id, CompanyId = companyId, CreatedAt = now.UtcDateTime };
        client.Set(edit, now);
        return client;
    }

    /// <summary>Replaces every field the form carries: <c>PUT</c> is a full replacement, so there is no "leave this one alone".</summary>
    internal void Apply(ClientEdit edit, DateTimeOffset now)
    {
        Set(edit, now);
        LockVersion++;
    }

    private void Set(ClientEdit edit, DateTimeOffset now)
    {
        Name = edit.Name;
        Location = edit.Location;
        Industry = edit.Industry;
        Notes = edit.Notes;
        Status = edit.Status;
        AccountManagerId = edit.AccountManagerId;
        UpdatedAt = now.UtcDateTime;
    }
}
