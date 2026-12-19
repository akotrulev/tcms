namespace Tcms.Tenancy.UnitTests;

[TestFixture]
public sealed class CompanyContextTests
{
    private static readonly Guid Acme = Guid.Parse("0193f000-0000-7000-8000-00000000a001");
    private static readonly Guid Globex = Guid.Parse("0193f000-0000-7000-8000-00000000a002");

    [Test]
    public void Should_HoldNeitherCompanyNorInstance_When_NobodySetIt()
    {
        var context = new CompanyContext();

        Assert.Multiple(() =>
        {
            Assert.That(context.CompanyId, Is.Null);
            Assert.That(context.IsInstance, Is.False);
        });
    }

    [Test]
    public void Should_HoldTheCompany_When_EnteredForOne()
    {
        var context = new CompanyContext();

        context.EnterCompany(Acme);

        Assert.Multiple(() =>
        {
            Assert.That(context.CompanyId, Is.EqualTo(Acme));
            Assert.That(context.IsInstance, Is.False);
        });
    }

    [Test]
    public void Should_BeTheInstanceWithNoCompany_When_EnteredForTheInstance()
    {
        var context = new CompanyContext();

        context.EnterInstance();

        Assert.Multiple(() =>
        {
            Assert.That(context.CompanyId, Is.Null);
            Assert.That(context.IsInstance, Is.True);
        });
    }

    [Test]
    public void Should_RefuseASecondCompany_When_AlreadySet()
    {
        var context = new CompanyContext();
        context.EnterCompany(Acme);

        Assert.Multiple(() =>
        {
            Assert.That(() => context.EnterCompany(Globex), Throws.InvalidOperationException);
            Assert.That(context.CompanyId, Is.EqualTo(Acme));
        });
    }

    [Test]
    public void Should_RefuseTheInstance_When_ACompanyIsSet()
    {
        var context = new CompanyContext();
        context.EnterCompany(Acme);

        Assert.Multiple(() =>
        {
            Assert.That(context.EnterInstance, Throws.InvalidOperationException);
            Assert.That(context.IsInstance, Is.False);
        });
    }

    [Test]
    public void Should_RefuseACompany_When_TheInstanceIsSet()
    {
        var context = new CompanyContext();
        context.EnterInstance();

        Assert.Multiple(() =>
        {
            Assert.That(() => context.EnterCompany(Acme), Throws.InvalidOperationException);
            Assert.That(context.CompanyId, Is.Null);
        });
    }

    [Test]
    public void Should_RefuseTheEmptyId_When_EnteringACompany()
    {
        var context = new CompanyContext();

        Assert.Multiple(() =>
        {
            Assert.That(() => context.EnterCompany(Guid.Empty), Throws.ArgumentException);
            Assert.That(() => context.EnterCompany(Acme), Throws.Nothing);
        });
    }
}
