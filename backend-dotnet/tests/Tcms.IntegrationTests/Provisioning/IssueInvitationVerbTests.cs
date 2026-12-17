using Tcms.Identity;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Provisioning;

/// <summary>
/// <c>issue-invitation</c> — the operator's way to deliver a link when nothing was emailed, driven through the verb.
/// Ported from the Java <c>IssueInvitationServiceTest</c> (<c>backend/src/test/java/com/tcms/provisioning/</c>); the
/// links are read from the verbs' stdout and redeemed through <see cref="IInvitationService"/> on the run's host
/// (<see cref="InvitationFlow"/>), as the Java redeemed them through its <c>InvitationService</c>.
/// </summary>
/// <remarks>
/// The load-bearing property: re-issuing kills the previous token rather than adding a second live one — otherwise
/// "here is a fresh link" would mean two ways into the account, one in a mailbox the operator does not control.
/// </remarks>
[TestFixture]
[Category("DotnetOnly")]
public sealed class IssueInvitationVerbTests : OperatorVerbTest
{
    private const string GoodPassword = "correct-horse-battery";

    private InvitationFlow Invitations => new(App);

    [Test]
    public async Task Should_PrintANewLink_When_TheMemberWasInvitedAndNeverAccepted()
    {
        var draft = CompanyDraft.For("iss-basic", Ids);
        var provisioned = await Verbs.ProvisionedAsync(draft, Cancellation);

        var run = await Verbs.IssueInvitationAsync(draft.Slug, draft.AdminEmail, Cancellation);

        Assert.That(run.ExitCode, Is.EqualTo(0), run.ToString());
        var issued = new VerbOutput(run);
        Assert.Multiple(() =>
        {
            Assert.That(issued.CompanyId, Is.EqualTo(provisioned.CompanyId));
            Assert.That(issued.UserId, Is.EqualTo(provisioned.AdminUserId));
            Assert.That(issued.InvitationLink, Does.StartWith($"{TcmsAppFactory.InvitationBaseUrl}/accept-invitation?token="),
                "the link is the whole point of the command");
            Assert.That(run.Stdout, Does.Contain("it is single-use and expires"));
        });
    }

    [Test]
    public async Task Should_RedeemTheNewLink_When_Reissued()
    {
        var draft = CompanyDraft.For("iss-redeem", Ids);
        await Verbs.ProvisionedAsync(draft, Cancellation);

        var run = await Verbs.IssueInvitationAsync(draft.Slug, draft.AdminEmail, Cancellation);

        Assert.That(run.ExitCode, Is.EqualTo(0), run.ToString());
        var accepted = await Invitations.AcceptAsync(new VerbOutput(run).InvitationSecret, GoodPassword, Cancellation);
        Assert.That(accepted, Is.InstanceOf<InvitationAcceptance.Accepted>());
    }

    [Test]
    public async Task Should_KillTheOldLink_When_Reissued()
    {
        var draft = CompanyDraft.For("iss-kill", Ids);
        var provisioned = await Verbs.ProvisionedAsync(draft, Cancellation);

        var run = await Verbs.IssueInvitationAsync(draft.Slug, draft.AdminEmail, Cancellation);

        Assert.That(run.ExitCode, Is.EqualTo(0), run.ToString());
        var original = provisioned.InvitationSecret;
        var reissued = new VerbOutput(run).InvitationSecret;
        var oldAnswer = await Invitations.AcceptAsync(original, GoodPassword, Cancellation);
        var newAnswer = await Invitations.AcceptAsync(reissued, GoodPassword, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(reissued, Is.Not.EqualTo(original), "a replacement that reused the secret would not be a replacement");
            Assert.That(oldAnswer, Is.InstanceOf<InvitationAcceptance.Refused>(),
                "a link in a mailbox the operator does not control must not survive a new one");
            Assert.That(newAnswer, Is.InstanceOf<InvitationAcceptance.Accepted>(),
                "the old one failed because it was replaced, not because the membership broke");
        });
    }

    [Test]
    public async Task Should_LeaveOneLiveLink_When_ReissuedTwice()
    {
        var draft = CompanyDraft.For("iss-twice", Ids);
        await Verbs.ProvisionedAsync(draft, Cancellation);

        var firstRun = await Verbs.IssueInvitationAsync(draft.Slug, draft.AdminEmail, Cancellation);
        var secondRun = await Verbs.IssueInvitationAsync(draft.Slug, draft.AdminEmail, Cancellation);

        Assert.That(new[] { firstRun.ExitCode, secondRun.ExitCode }, Is.EqualTo(new[] { 0, 0 }), $"{firstRun}{Environment.NewLine}{secondRun}");
        var first = new VerbOutput(firstRun).InvitationSecret;
        var second = new VerbOutput(secondRun).InvitationSecret;
        var firstAnswer = await Invitations.AcceptAsync(first, GoodPassword, Cancellation);
        var secondAnswer = await Invitations.AcceptAsync(second, GoodPassword, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(first, Is.Not.EqualTo(second));
            Assert.That(firstAnswer, Is.InstanceOf<InvitationAcceptance.Refused>());
            Assert.That(secondAnswer, Is.InstanceOf<InvitationAcceptance.Accepted>());
        });
    }

    [Test]
    public async Task Should_IssueNothing_When_NoCompanyHasTheSlug()
    {
        var slug = CompanyDraft.For("iss-no-such-company", Ids).Slug;

        var run = await Verbs.IssueInvitationAsync(slug, "anyone@example.test", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(1), run.ToString());
            Assert.That(run.Stdout, Does.Contain($"No company has the slug '{slug}'. Nothing was issued."));
            Assert.That(new VerbOutput(run).InvitationLink, Is.Null);
        });
    }

    [Test]
    public async Task Should_IssueNothing_When_TheAddressIsNotAMember()
    {
        var draft = CompanyDraft.For("iss-stranger", Ids);
        await Verbs.ProvisionedAsync(draft, Cancellation);
        var stranger = $"nobody@{draft.Slug}.test";

        var run = await Verbs.IssueInvitationAsync(draft.Slug, stranger, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(1), run.ToString());
            Assert.That(run.Stdout, Does.Contain($"{stranger} is not a member of '{draft.Slug}'. Nothing was issued."));
            Assert.That(new VerbOutput(run).InvitationLink, Is.Null);
        });
    }

    [Test]
    public async Task Should_IssueNothing_When_TheMemberHasAlreadyAccepted()
    {
        var draft = CompanyDraft.For("iss-active", Ids);
        var provisioned = await Verbs.ProvisionedAsync(draft, Cancellation);
        var accepted = await Invitations.AcceptAsync(provisioned.InvitationSecret, GoodPassword, Cancellation);
        Assert.That(accepted, Is.InstanceOf<InvitationAcceptance.Accepted>(), "precondition: the administrator accepted");

        var run = await Verbs.IssueInvitationAsync(draft.Slug, draft.AdminEmail, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(1), $"an invitation for a live account would be a way to take one over:{Environment.NewLine}{run}");
            Assert.That(run.Stdout, Does.Contain($"{draft.AdminEmail} has already accepted and is an ACTIVE member of '{draft.Slug}'."));
            Assert.That(new VerbOutput(run).InvitationLink, Is.Null);
        });
    }
}
