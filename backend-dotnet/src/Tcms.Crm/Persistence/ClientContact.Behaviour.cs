namespace Tcms.Crm.Persistence;

/// <summary>The Java <c>ClientContact</c>'s factory and its one mutator. Contact information only: there is no login to create here.</summary>
public sealed partial class ClientContact
{
    /// <param name="companyId">The open company, never a request value.</param>
    internal static ClientContact Create(Guid id, Guid companyId, Guid clientId, ContactEdit edit, DateTimeOffset now)
    {
        var contact = new ClientContact { Id = id, CompanyId = companyId, ClientId = clientId, CreatedAt = now.UtcDateTime };
        contact.Set(edit, now);
        return contact;
    }

    internal void Apply(ContactEdit edit, DateTimeOffset now)
    {
        Set(edit, now);
        LockVersion++;
    }

    private void Set(ContactEdit edit, DateTimeOffset now)
    {
        Name = edit.Name;
        Role = edit.Role;
        Email = edit.Email;
        Phone = edit.Phone;
        UpdatedAt = now.UtcDateTime;
    }
}
