namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// An <c>identity_provider</c> row of kind LDAP as <see cref="Seed.DirectoryProviderAsync"/> writes it. The defaults are
/// the Java <c>LdapLoginEndpointTest.liveProvider</c>'s: search <c>(mail={0})</c> under <c>ou=people</c>, the subject in
/// <c>entryUUID</c>, enabled, auto-link on, no JIT.
/// </summary>
public sealed record DirectoryProviderRow
{
    public required string Url { get; init; }

    public bool StartTls { get; init; }

    public string BindDn { get; init; } = LdapDirectoryFixture.ServiceDn;

    public required byte[] SealedBindPassword { get; init; }

    public string UserSearchBase { get; init; } = LdapDirectoryFixture.PeopleBase;

    public string UserSearchFilter { get; init; } = "(mail={0})";

    public string UserIdAttribute { get; init; } = "entryUUID";

    public string EmailAttribute { get; init; } = "mail";

    public string DisplayNameAttribute { get; init; } = "cn";

    public bool AutoLinkVerifiedEmail { get; init; } = true;

    public bool Enabled { get; init; } = true;
}
