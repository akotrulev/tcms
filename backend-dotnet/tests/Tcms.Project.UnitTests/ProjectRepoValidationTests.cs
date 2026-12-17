using Tcms.Project.Persistence;

namespace Tcms.Project.UnitTests;

/// <summary>The Java <c>ProjectRepoService.validate</c>: five required, trimmed, bounded values and a name unique without case.</summary>
[TestFixture]
public sealed class ProjectRepoValidationTests
{
    private static readonly ProjectRepoBody Storefront = new(" acme-storefront ", "git@x:acme.git", "main", "/", "npm ci && npm test");

    private static ProjectRepo Row(string name) =>
        ProjectRepo.Add(TestIds.Next(), Guid.Empty, Guid.Empty, 0, new ProjectRepoValues(name, "u", "b", "/", "c"), Guid.Empty, DateTimeOffset.UnixEpoch);

    [Test]
    public void Should_TrimTheValues_When_TheBodyIsValid()
    {
        var (values, errors) = ProjectRepoService.Validate(Storefront, [], null);

        Assert.Multiple(() =>
        {
            Assert.That(values, Is.EqualTo(new ProjectRepoValues("acme-storefront", "git@x:acme.git", "main", "/", "npm ci && npm test")));
            Assert.That(errors, Is.Empty);
        });
    }

    [Test]
    public void Should_FileOneFieldForTheWholeBody_When_NoBodyIsSent()
    {
        var (values, errors) = ProjectRepoService.Validate(null, [], null);

        Assert.Multiple(() =>
        {
            Assert.That(values, Is.Null);
            Assert.That(errors.Keys, Is.EqualTo(new[] { "name" }));
        });
    }

    [Test]
    public void Should_FileEveryField_When_EveryFieldIsBlankOrTooLong()
    {
        var (values, errors) = ProjectRepoService.Validate(
            new ProjectRepoBody(" ", new string('u', ProjectRepoService.MaxUrl + 1), null, "", "  "), [], null);

        Assert.Multiple(() =>
        {
            Assert.That(values, Is.Null);
            Assert.That(errors.Keys, Is.EqualTo(new[] { "name", "url", "defaultBranch", "subdirectory", "buildCommand" }));
            Assert.That(errors["url"], Is.EqualTo(new[] { "Keep this to 500 characters or fewer." }));
        });
    }

    [Test]
    public void Should_RefuseTheName_When_AnotherRowHoldsItInAnyCase()
    {
        var (values, errors) = ProjectRepoService.Validate(Storefront, [Row("ACME-STOREFRONT")], null);

        Assert.Multiple(() =>
        {
            Assert.That(values, Is.Null);
            Assert.That(errors["name"].Single(), Does.StartWith("This project already has a repository called \"acme-storefront\"."));
        });
    }

    [Test]
    public void Should_AcceptTheName_When_TheRowHoldingItIsTheOneEdited()
    {
        var row = Row("acme-storefront");

        var (values, _) = ProjectRepoService.Validate(Storefront, [row], row.Id);

        Assert.That(values, Is.Not.Null);
    }
}
