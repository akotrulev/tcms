namespace Tcms.Provisioning.UnitTests;

[TestFixture]
public sealed class ProvisionCompanyRequestTests
{
    [Test]
    public void Should_TrimEveryField_When_TheOperatorPastedSpaces()
    {
        var request = ProvisionCompanyRequest.Create(
            " acme-2 ", " Acme ", " ops@acme.test ", " Ops ", FirstProjectRequest.Create(" OLB ", " Banking "));

        Assert.That(
            (request.Slug, request.DisplayName, request.AdminEmail, request.AdminName, request.FirstProject?.Key, request.FirstProject?.Name),
            Is.EqualTo(("acme-2", "Acme", "ops@acme.test", "Ops", "OLB", "Banking")));
    }

    [TestCase("Acme")]
    [TestCase("acme corp")]
    [TestCase("-acme")]
    [TestCase("acme-")]
    [TestCase("acme--corp")]
    public void Should_RefuseTheSlug_When_TheDatabaseWould(string slug)
    {
        Assert.That(() => ProvisionCompanyRequest.Create(slug, "Acme", "ops@acme.test", "Ops", null),
            Throws.TypeOf<OperatorUsageException>().With.Message.Contains($"(got '{slug}')"));
    }

    [TestCase("ops")]
    [TestCase("ops@acme")]
    [TestCase("ops@@acme.test")]
    [TestCase("ops team@acme.test")]
    public void Should_RefuseTheAddress_When_ItCouldNotBeRouted(string email)
    {
        Assert.That(() => ProvisionCompanyRequest.Create("acme", "Acme", email, "Ops", null),
            Throws.TypeOf<OperatorUsageException>().With.Message.EqualTo($"admin email is not an address: '{email}'"));
    }

    [TestCase("O")]
    [TestCase("olb")]
    [TestCase("OLB-1")]
    [TestCase("ABCDEFGHIJK")]
    public void Should_RefuseTheProjectKey_When_ItIsOutsideTheContractsPattern(string key)
    {
        Assert.That(() => FirstProjectRequest.Create(key, "Banking"),
            Throws.TypeOf<OperatorUsageException>().With.Message.Contains($"(got '{key}')"));
    }
}
