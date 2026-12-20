using Tcms.Identity;

namespace Tcms.Billing.UnitTests;

/// <summary>Grants as the role ids a rung can name, with the project's grant replacing the company-wide one.</summary>
[TestFixture]
public sealed class HeldRolesTests
{
    private static readonly Guid Person = new("50008000-0000-4000-8000-000000000001");
    private static readonly Guid Named = new("50008000-0000-4000-8000-000000000002");
    private static readonly Guid Elsewhere = new("50008000-0000-4000-8000-000000000003");
    private static readonly Guid Lead = new("50008000-0000-4000-8000-000000000004");
    private static readonly Guid Engineer = new("50008000-0000-4000-8000-000000000005");

    private static readonly Dictionary<string, Guid> Catalogue =
        new(StringComparer.Ordinal) { ["Test Lead"] = Lead, ["Test Engineer"] = Engineer };

    private static readonly HeldRoles Held = PersonRoles.Of(
        [
            new HeldProjectRole(Person, Named, "Test Engineer"),
            new HeldProjectRole(Person, null, "Test Lead"),
            new HeldProjectRole(Person, Elsewhere, "Not a role"),
        ],
        Catalogue);

    [Test]
    public void Should_HoldTheProjectsGrantAlone_When_OneNamesTheProject() =>
        Assert.That(Held.On(Person, Named), Is.EqualTo(new[] { Engineer }));

    [Test]
    public void Should_HoldTheCompanyWideRole_When_TheOnlyGrantOnAProjectIsUnknown() =>
        Assert.That(Held.On(Person, Elsewhere), Is.EqualTo(new[] { Lead }));

    [Test]
    public void Should_HoldNothing_When_ThePersonHasNoGrant() => Assert.That(Held.On(Named, Named), Is.Empty);
}
