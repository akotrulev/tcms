using Tcms.Http.Contract;

namespace Tcms.Identity.UnitTests;

/// <summary>The Java <c>MembershipInviteService</c>'s field errors, all at once, with nothing that reads the database.</summary>
[TestFixture]
public sealed class MembershipInviteValidationTests
{
    [Test]
    public void Should_AcceptThePayload_When_BothFieldsAreSound()
    {
        Assert.That(MembershipInviteService.Validate(new UserInvitationInput("New Comer", "new.comer@acme.test")), Is.Null);
    }

    [Test]
    public void Should_ReportBothFields_When_BothAreBlank()
    {
        var errors = MembershipInviteService.Validate(new UserInvitationInput(" ", ""));

        Assert.Multiple(() =>
        {
            Assert.That(errors?["email"], Is.EqualTo(new[] { "Enter the email address to invite." }));
            Assert.That(errors?["displayName"], Is.EqualTo(new[] { "Enter the name to show for this person." }));
        });
    }

    [TestCase("no-at-sign.test")]
    [TestCase("two words@acme.test")]
    [TestCase("nodot@acme")]
    public void Should_RefuseTheAddress_When_ItIsNotShapedLikeOne(string email)
    {
        var errors = MembershipInviteService.Validate(new UserInvitationInput("New Comer", email));

        Assert.That(errors?["email"], Is.EqualTo(new[] { "Enter a valid email address." }));
    }

    [Test]
    public void Should_RefuseTheAddress_When_ItIsLongerThan320Characters()
    {
        var errors = MembershipInviteService.Validate(new UserInvitationInput("New Comer", new string('a', 310) + "@acme.test1"));

        Assert.That(errors?["email"], Is.EqualTo(new[] { "That email address is too long." }));
    }

    [Test]
    public void Should_RefuseTheName_When_ItIsLongerThan200Characters()
    {
        var errors = MembershipInviteService.Validate(new UserInvitationInput(new string('n', 201), "new.comer@acme.test"));

        Assert.That(errors?["displayName"], Is.EqualTo(new[] { "Keep the name to 200 characters or fewer." }));
    }
}
