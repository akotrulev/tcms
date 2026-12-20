using Tcms.Identity.Persistence;

namespace Tcms.Provisioning.UnitTests;

/// <summary>Who may be made Instance Admin, whom the grant is attributed to, and what the operator is told.</summary>
[TestFixture]
public sealed class GrantInstanceAdminTests
{
    private const string Email = "ops@acme.test";

    private static readonly DateTimeOffset Now = new(2026, 12, 17, 8, 0, 0, TimeSpan.Zero);
    private static readonly Guid UserId = new("7d000000-0000-4000-8000-000000000001");
    private static readonly Guid GrantId = new("7d000000-0000-4000-8000-000000000002");

    /// <summary>The Java <c>GrantInstanceAdminServiceTest.recordsTheActor</c> (plan 026 D21): no verb passes an actor.</summary>
    [Test]
    public void Should_RecordTheGrantingOperator_When_ThereIsOne()
    {
        var operatorId = new Guid("7d000000-0000-4000-8000-000000000003");

        var (_, grant) = GrantInstanceAdminService.Decide(Invited(), false, operatorId, GrantId, Now);

        Assert.That((grant?.GrantedBy, grant?.UserId, grant?.RoleId), Is.EqualTo(((Guid?)operatorId, (Guid?)UserId, (Guid?)Role.InstanceAdminId)));
    }

    [Test]
    public void Should_GrantAndSayItIsInert_When_TheAccountHasNotAccepted()
    {
        var (result, grant) = GrantInstanceAdminService.Decide(Invited(), false, null, GrantId, Now);

        Assert.Multiple(() =>
        {
            Assert.That(result, Is.EqualTo(new GrantInstanceAdminResult.Granted(UserId, "Ops", false)));
            Assert.That(grant, Is.Not.Null);
        });
    }

    [Test]
    public void Should_WriteNothing_When_TheRoleIsAlreadyHeld()
    {
        var user = Invited();
        user.Activate(null, Now);

        var (result, grant) = GrantInstanceAdminService.Decide(user, true, null, GrantId, Now);

        Assert.Multiple(() =>
        {
            Assert.That(result, Is.EqualTo(new GrantInstanceAdminResult.AlreadyHeld(UserId, true)));
            Assert.That(grant, Is.Null);
        });
    }

    [TestCase(false)]
    [TestCase(true)]
    public void Should_RefuseAndWriteNothing_When_TheAccountIsDeactivated(bool alreadyHeld)
    {
        var user = Invited();
        user.Deactivate(Now);

        var (result, grant) = GrantInstanceAdminService.Decide(user, alreadyHeld, null, GrantId, Now);

        Assert.Multiple(() =>
        {
            Assert.That(result, Is.InstanceOf<GrantInstanceAdminResult.UserDeactivated>());
            Assert.That(grant, Is.Null, "inert today and live the moment anyone reactivated them");
        });
    }

    [Test]
    public void Should_ExitZeroWithNoNote_When_AnActiveAccountIsGranted()
    {
        var answer = GrantInstanceAdminCommand.Report(new GrantInstanceAdminResult.Granted(UserId, "Ops", true), Email);

        Assert.Multiple(() =>
        {
            Assert.That(answer.ExitCode, Is.EqualTo(OperatorExitCodes.Ok));
            Assert.That(answer.Lines, Is.EqualTo(new[]
            {
                $"User id: {UserId}",
                "Name: Ops",
                "",
                "ops@acme.test is now an Instance Admin — every permission, every company on this instance.",
            }));
        });
    }

    [Test]
    public void Should_ExitZeroWithTheNote_When_AnInvitedAccountAlreadyHeldIt()
    {
        var answer = GrantInstanceAdminCommand.Report(new GrantInstanceAdminResult.AlreadyHeld(UserId, false), Email);

        Assert.Multiple(() =>
        {
            Assert.That(answer.ExitCode, Is.EqualTo(OperatorExitCodes.Ok));
            Assert.That(answer.Lines[^1], Does.StartWith("NOTE: this account has not accepted its invitation yet"));
        });
    }

    [Test]
    public void Should_ExitOneShowingHowToCreateTheAccount_When_ThereIsNone()
    {
        var answer = GrantInstanceAdminCommand.Report(new GrantInstanceAdminResult.NoSuchUser(), Email);

        Assert.Multiple(() =>
        {
            Assert.That(answer.ExitCode, Is.EqualTo(OperatorExitCodes.Failed));
            Assert.That(answer.Lines[^1], Is.EqualTo("                    --admin-email=ops@acme.test --admin-name=<name>"));
        });
    }

    [Test]
    public void Should_ExitOne_When_TheAccountIsDeactivated()
    {
        var answer = GrantInstanceAdminCommand.Report(new GrantInstanceAdminResult.UserDeactivated(), Email);

        Assert.Multiple(() =>
        {
            Assert.That(answer.ExitCode, Is.EqualTo(OperatorExitCodes.Failed));
            Assert.That(answer.Lines[0], Is.EqualTo("ops@acme.test is DEACTIVATED. Nothing was granted."));
        });
    }

    private static AppUser Invited() => AppUser.Invite(UserId, Email, "Ops", Now);
}
