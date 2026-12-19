using Tcms.Identity.Persistence;
using ContractKind = Tcms.Http.Contract.IdentityProviderKind;

namespace Tcms.Identity.UnitTests.Federation;

/// <summary>What a provider row keeps across an edit, and what an administrator is shown of it.</summary>
[TestFixture]
public sealed class IdentityProviderEntityTests
{
    private static readonly DirectorySettings Directory = new(
        "ldaps://dc.acme.test", "cn=svc", [9, 9], false, "ou=people", "(mail={0})", "entryUUID", "mail", "cn");

    [Test]
    public void Should_RegisterDisabled_When_AnIssuerIsRegistered() =>
        Assert.That(
            IdentityProvider.RegisterIssuer(Guid.Empty, Providers.Company, "k", "n", "https://i", "c", null, Guid.Empty, Providers.Now).Enabled,
            Is.False);

    [Test]
    public void Should_KeepTheStoredSecret_When_AnEditLeavesItBlank()
    {
        var provider = Providers.Issuer(secret: [1, 2, 3]);

        provider.ApplyEdit(new ProviderEdit("Renamed", "https://idp.acme.test", "tcms", null, Providers.NoDirectory, false, false, null, true), Guid.Empty, Providers.Now);

        Assert.That(provider.ClientSecretEncrypted, Is.EqualTo(new byte[] { 1, 2, 3 }));
    }

    [Test]
    public void Should_ReplaceTheStoredSecret_When_AnEditSuppliesOne()
    {
        var provider = Providers.Issuer(secret: [1, 2, 3]);

        provider.ApplyEdit(new ProviderEdit("Acme", "https://idp.acme.test", "tcms", [4], Providers.NoDirectory, false, false, null, true), Guid.Empty, Providers.Now);

        Assert.That(provider.ClientSecretEncrypted, Is.EqualTo(new byte[] { 4 }));
    }

    [Test]
    public void Should_KeepTheBindPassword_When_ADirectoryEditLeavesItBlank()
    {
        var provider = IdentityProvider.RegisterDirectory(Guid.Empty, Providers.Company, "ad", "AD", Directory, Guid.Empty, Providers.Now);

        provider.ApplyEdit(
            new ProviderEdit("AD", "ldaps://dc.acme.test", null, null, Directory with { BindPasswordEncrypted = null }, false, false, null, true),
            Guid.Empty,
            Providers.Now);

        Assert.That(provider.BindPasswordEncrypted, Is.EqualTo(new byte[] { 9, 9 }));
    }

    [Test]
    public void Should_SayOnlyWhetherCredentialsAreStored_When_Viewed()
    {
        var view = IdentityProviderViews.Of(IdentityProvider.RegisterDirectory(Guid.Empty, Providers.Company, "ad", "AD", Directory, Guid.Empty, Providers.Now));

        Assert.Multiple(() =>
        {
            Assert.That(view.BindPasswordSet, Is.True, "bind password stored");
            Assert.That(view.ClientSecretSet, Is.False, "no client secret");
            Assert.That(view.Kind, Is.EqualTo(ContractKind.LDAP), "kind");
            Assert.That(view.CreatedAt.Offset, Is.EqualTo(TimeSpan.Zero), "UTC");
        });
    }
}
