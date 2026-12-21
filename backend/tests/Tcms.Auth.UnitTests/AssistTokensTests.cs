using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Tcms.Http;

namespace Tcms.Auth.UnitTests;

/// <summary>The assistant credential (plan 039): fifteen minutes exactly, and never mistaken for a session.</summary>
[TestFixture]
public sealed class AssistTokensTests
{
    private const string Secret = "unit-test-signing-secret-of-at-least-thirty-two-chars";

    private static readonly Guid User = Guid.Parse("e3900000-0000-4000-8000-000000000001");
    private static readonly Guid Company = Guid.Parse("e3900000-0000-4000-8000-0000000000c0");
    private static readonly Guid Row = Guid.Parse("e3900000-0000-4000-8000-0000000000d0");

    private FakeTimeProvider clock = null!;
    private AssistTokens tokens = null!;

    [SetUp]
    public void StartTheClock()
    {
        clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 21, 9, 0, 0, TimeSpan.Zero));
        tokens = Assist(Secret, "tcms");
    }

    [Test]
    public async Task Should_CarryTheUserCompanyAndRowForFifteenMinutes_When_Issued()
    {
        var credential = tokens.Issue(User, Company, Row);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await tokens.VerifyAsync(credential.Token), Is.EqualTo(new AssistClaims(User, Company, Row)));
            Assert.That(credential.ExpiresAt, Is.EqualTo(new DateTimeOffset(2026, 12, 21, 9, 15, 0, TimeSpan.Zero)));
            Assert.That(new JsonWebToken(credential.Token).Typ, Is.EqualTo("at+assist"));
        });
    }

    [TestCase(899, true)]
    [TestCase(900, false)]
    public async Task Should_StopAtFifteenMinutesWithNoSkew(int seconds, bool accepted)
    {
        var credential = tokens.Issue(User, Company, Row);
        clock.Advance(TimeSpan.FromSeconds(seconds));

        Assert.That(await tokens.VerifyAsync(credential.Token) is not null, Is.EqualTo(accepted));
    }

    [TestCase("another-signing-secret-of-at-least-thirty-two-chars", "tcms")]
    [TestCase(Secret, "someone-else")]
    public async Task Should_Refuse_When_AnotherKeyOrIssuerSignedIt(string secret, string issuer)
    {
        var foreign = Assist(secret, issuer).Issue(User, Company, Row);

        Assert.That(await tokens.VerifyAsync(foreign.Token), Is.Null);
    }

    [Test]
    public async Task Should_RefuseASession_When_AskedForACredential()
    {
        var session = Sessions().Issue(User, Company, 1, rememberMe: false);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await tokens.VerifyAsync(session.Token), Is.Null);
            Assert.That(tokens.Claims(session.Token), Is.False);
        });
    }

    [Test]
    public async Task Should_RefuseACredential_When_AskedForASession()
    {
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            TokenType = "at+assist",
            Issuer = "tcms",
            IssuedAt = clock.GetUtcNow().UtcDateTime,
            Expires = clock.GetUtcNow().AddMinutes(15).UtcDateTime,
            Claims = new Dictionary<string, object> { ["sub"] = User.ToString(), ["pv"] = 1 },
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Secret)), SecurityAlgorithms.HmacSha256),
        });

        Assert.That(await Sessions().VerifyAsync(token), Is.Null);
    }

    [TestCase(null)]
    [TestCase("not-a-jwt")]
    [TestCase("!!!.???.###")]
    public void Should_NotClaimIt_When_TheBearerIsNotAReadableCredential(string? bearer) =>
        Assert.That(tokens.Claims(bearer), Is.False);

    [Test]
    public void Should_ClaimIt_When_TheHeaderSaysSo() => Assert.That(tokens.Claims(tokens.Issue(User, Company, Row).Token), Is.True);

    private static IOptions<JwtOptions> Jwt(string secret, string issuer) =>
        Options.Create(new JwtOptions { Secret = secret, Issuer = issuer });

    private AssistTokens Assist(string secret, string issuer) => new(Jwt(secret, issuer), clock, new UuidV7IdGenerator(clock));

    private SessionTokens Sessions() => new(Jwt(Secret, "tcms"), clock, new UuidV7IdGenerator(clock));
}
