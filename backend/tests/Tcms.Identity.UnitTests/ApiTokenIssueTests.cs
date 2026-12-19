using Tcms.Identity.Persistence;

namespace Tcms.Identity.UnitTests;

/// <summary>Minting a secret and the token row with its lookup beside it; revoking once.</summary>
[TestFixture]
public sealed class ApiTokenIssueTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 11, 0, 0, TimeSpan.FromHours(2));
    private static readonly Guid Company = new("0000b600-0000-0000-0000-0000000000c1");
    private static readonly Guid TokenId = new("0000b600-0000-0000-0000-0000000000d1");
    private static readonly Guid Owner = new("0000b600-0000-0000-0000-0000000000a1");
    private static readonly ApiTokenSecret Secret = new("tcms_abcdefghijklmnop", "digest", "tcms_abcdefg");

    [Test]
    public void Should_MarkThirtyTwoBytesAsBase64Url_When_ASecretIsMinted()
    {
        var secret = ApiTokenSecrets.NewSecret();

        Assert.Multiple(() =>
        {
            Assert.That(secret.Secret, Does.Match("^tcms_[A-Za-z0-9_-]{43}$"));
            Assert.That(secret.Hash, Is.EqualTo(ApiTokenSecrets.Hash(secret.Secret)));
            Assert.That(secret.Prefix, Is.EqualTo(secret.Secret[..12]));
        });
    }

    [Test]
    public void Should_Differ_When_TwoSecretsAreMinted()
    {
        var first = ApiTokenSecrets.NewSecret();
        var second = ApiTokenSecrets.NewSecret();

        Assert.That(second.Secret, Is.Not.EqualTo(first.Secret));
    }

    [Test]
    public void Should_KeepTheSecretOutOfItsText_When_ASecretIsFormatted()
    {
        Assert.That(Secret.ToString(), Is.EqualTo("ApiTokenSecret { Prefix = tcms_abcdefg }"));
    }

    [Test]
    public void Should_StoreThePrefixAndWriteTheLookup_When_ATokenIsIssued()
    {
        var minted = ApiToken.Issue(TokenId, Company, "CI", Secret, Owner, Role.AutomationServiceId, null, Now.AddDays(1), Now);

        Assert.Multiple(() =>
        {
            Assert.That(minted.Token.TokenPrefix, Is.EqualTo("tcms_abcdefg"));
            Assert.That(minted.Token.ExpiresAt, Is.EqualTo(new DateTime(2026, 12, 18, 9, 0, 0, DateTimeKind.Utc)));
            Assert.That(minted.Token.CreatedAt, Is.EqualTo(new DateTime(2026, 12, 17, 9, 0, 0, DateTimeKind.Utc)));
            Assert.That(minted.Lookup.TokenHash, Is.EqualTo("digest"));
            Assert.That(minted.Lookup.TokenId, Is.EqualTo(TokenId));
            Assert.That(minted.Lookup.CompanyId, Is.EqualTo(Company));
        });
    }

    [Test]
    public void Should_LeaveTheExpiryOpen_When_NoneIsAsked()
    {
        var minted = ApiToken.Issue(TokenId, Company, "CI", Secret, Owner, Role.AutomationServiceId, null, null, Now);

        Assert.That(minted.Token.ExpiresAt, Is.Null);
    }

    [Test]
    public void Should_KeepTheFirstTimestamp_When_ATokenIsRevokedTwice()
    {
        var token = ApiToken.Issue(TokenId, Company, "CI", Secret, Owner, Role.AutomationServiceId, null, null, Now).Token;

        var first = token.Revoke(Now);
        var second = token.Revoke(Now.AddHours(1));

        Assert.Multiple(() =>
        {
            Assert.That(first, Is.True);
            Assert.That(second, Is.False);
            Assert.That(token.RevokedAt, Is.EqualTo(Now.UtcDateTime));
            Assert.That(token.IsUsable(Now), Is.False);
        });
    }
}
