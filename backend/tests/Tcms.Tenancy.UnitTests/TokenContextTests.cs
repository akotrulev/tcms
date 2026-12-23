namespace Tcms.Tenancy.UnitTests;

/// <summary>The API-token context is entered once per scope, like the company (plan 025 §5).</summary>
[TestFixture]
public sealed class TokenContextTests
{
    private static readonly ApiTokenPrincipal Token = new(
        new Guid("0000b300-0000-0000-0000-0000000000b1"),
        new Guid("0000b300-0000-0000-0000-0000000000c1"),
        new Guid("0000b300-0000-0000-0000-0000000000a1"),
        new Guid("0000b300-0000-0000-0000-0000000000d1"),
        null,
        "API");

    [Test]
    public void Should_HoldNoToken_When_TheScopeIsNotTokenAuthenticated()
    {
        Assert.That(new TokenContext().Token, Is.Null);
    }

    [Test]
    public void Should_HoldTheToken_When_ItIsEntered()
    {
        var context = new TokenContext();

        context.Enter(Token);

        Assert.That(context.Token, Is.SameAs(Token));
    }

    [Test]
    public void Should_Refuse_When_ASecondTokenIsEntered()
    {
        var context = new TokenContext();
        context.Enter(Token);

        Assert.That(() => context.Enter(Token with { ProjectId = Guid.Empty }), Throws.InvalidOperationException);
    }
}
