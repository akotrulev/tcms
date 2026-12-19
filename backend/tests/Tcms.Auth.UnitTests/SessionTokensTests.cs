using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using NSubstitute;
using Tcms.Http;

namespace Tcms.Auth.UnitTests;

/// <summary>What a session token carries and what verification refuses (the Java <c>SessionTokens</c>, <c>JwtConfiguration</c>).</summary>
[TestFixture]
public sealed class SessionTokensTests
{
    private const string Secret = "unit-test-signing-secret-of-at-least-thirty-two-chars";

    private static readonly Guid User = Guid.Parse("e3000000-0000-4000-8000-000000000001");
    private static readonly Guid Company = Guid.Parse("e3000000-0000-4000-8000-0000000000c0");

    private FakeTimeProvider clock = null!;
    private SessionTokens tokens = null!;

    [SetUp]
    public void StartTheClock()
    {
        clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 17, 9, 0, 0, TimeSpan.Zero));
        tokens = Tokens(Secret, "tcms");
    }

    [Test]
    public async Task Should_CarryTheUserCompanyAndEpoch_When_ASessionIsIssued()
    {
        var session = tokens.Issue(User, Company, 7, rememberMe: false);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await tokens.VerifyAsync(session.Token), Is.EqualTo(new SessionClaims(User, Company, 7)));
            Assert.That(session.ExpiresAt, Is.EqualTo(new DateTimeOffset(2026, 12, 17, 17, 0, 0, TimeSpan.Zero)));
        });
    }

    [Test]
    public async Task Should_CarryNoCompany_When_TheAccountBelongsToNone()
    {
        var session = tokens.Issue(User, null, 0, rememberMe: true);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await tokens.VerifyAsync(session.Token), Is.EqualTo(new SessionClaims(User, null, 0)));
            Assert.That(session.ExpiresAt, Is.EqualTo(new DateTimeOffset(2027, 1, 16, 9, 0, 0, TimeSpan.Zero)));
        });
    }

    [TestCase(59, true)]
    [TestCase(60, false)]
    public async Task Should_AllowAMinuteOfSkewAndNoMore_When_TheSessionHasExpired(int secondsPast, bool accepted)
    {
        var session = tokens.Issue(User, Company, 1, rememberMe: false);
        clock.Advance(TimeSpan.FromHours(8) + TimeSpan.FromSeconds(secondsPast));

        Assert.That(await tokens.VerifyAsync(session.Token) is not null, Is.EqualTo(accepted));
    }

    [Test]
    public async Task Should_Refuse_When_AnotherIssuerSignedWithTheSameKey()
    {
        var foreign = Tokens(Secret, "someone-else").Issue(User, Company, 1, rememberMe: false);

        Assert.That(await tokens.VerifyAsync(foreign.Token), Is.Null);
    }

    [Test]
    public async Task Should_Refuse_When_AnotherKeySignedIt()
    {
        var forged = Tokens("another-signing-secret-of-at-least-thirty-two-chars", "tcms").Issue(User, Company, 1, rememberMe: false);

        Assert.That(await tokens.VerifyAsync(forged.Token), Is.Null);
    }

    [TestCase("not-a-jwt")]
    [TestCase("")]
    public async Task Should_Refuse_When_TheTokenIsNotAJwt(string garbage)
    {
        Assert.That(await tokens.VerifyAsync(garbage), Is.Null);
    }

    [TestCase("not-a-guid", 1, null)]
    [TestCase("e3000000-0000-4000-8000-000000000001", null, null)]
    [TestCase("e3000000-0000-4000-8000-000000000001", 1, "not-a-guid")]
    public async Task Should_Refuse_When_AClaimIsMalformed(string subject, int? permissionVersion, string? company)
    {
        var claims = new Dictionary<string, object>(StringComparer.Ordinal) { ["sub"] = subject };
        AddIfPresent(claims, "pv", permissionVersion);
        AddIfPresent(claims, "co", company);

        Assert.That(await tokens.VerifyAsync(Signed(claims, expires: true)), Is.Null);
    }

    [Test]
    public async Task Should_Refuse_When_TheTokenNeverExpires()
    {
        var claims = new Dictionary<string, object>(StringComparer.Ordinal) { ["sub"] = User.ToString(), ["pv"] = 1 };

        Assert.That(await tokens.VerifyAsync(Signed(claims, expires: false)), Is.Null);
    }

    private SessionTokens Tokens(string secret, string issuer)
    {
        var ids = Substitute.For<IIdGenerator>();
        ids.NewId().Returns(Guid.Parse("e3000000-0000-4000-8000-0000000000aa"));
        return new SessionTokens(Options.Create(new JwtOptions { Secret = secret, Issuer = issuer }), clock, ids);
    }

    private string Signed(Dictionary<string, object> claims, bool expires) =>
        new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = "tcms",
            Expires = expires ? clock.GetUtcNow().AddHours(1).UtcDateTime : null,
            Claims = claims,
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Secret)), SecurityAlgorithms.HmacSha256),
        });

    private static void AddIfPresent(Dictionary<string, object> claims, string name, object? value)
    {
        if (value is not null)
        {
            claims[name] = value;
        }
    }
}
