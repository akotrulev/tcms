using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy;

namespace Tcms.Provisioning.UnitTests;

[TestFixture]
public sealed class IssueInvitationTests
{
    private static readonly Guid CompanyId = new("7d000000-0000-4000-8000-000000000001");
    private static readonly Guid UserId = new("7d000000-0000-4000-8000-000000000002");

    private static IEnumerable<TestCaseData> Refusals()
    {
        yield return new TestCaseData(new IssueInvitationResult.NoSuchCompany(), "No company has the slug 'acme'. Nothing was issued.")
            .SetArgDisplayNames("no company");
        yield return new TestCaseData(new IssueInvitationResult.NotAMember(), "ops@acme.test is not a member of 'acme'. Nothing was issued.")
            .SetArgDisplayNames("not a member");
        yield return new TestCaseData(
                new IssueInvitationResult.AlreadyActive(),
                "ops@acme.test has already accepted and is an ACTIVE member of 'acme'. Nothing was issued.")
            .SetArgDisplayNames("already active");
    }

    [Test]
    public void Should_PrintTheLinkOnce_When_OneWasIssued()
    {
        var issued = new IssueInvitationResult.Issued(
            CompanyId, UserId, "Ops", "http://localhost:5173/accept-invitation?token=secret", new(2026, 12, 24, 9, 30, 0, TimeSpan.Zero));

        var answer = IssueInvitationCommand.Report(issued, "acme", "ops@acme.test");

        Assert.Multiple(() =>
        {
            Assert.That(answer.ExitCode, Is.EqualTo(OperatorExitCodes.Ok));
            Assert.That(answer.Lines, Is.EqualTo(new[]
            {
                $"Company id: {CompanyId}",
                $"User id: {UserId}",
                "Name: Ops",
                "",
                "A NEW invitation was issued. Any link previously sent to ops@acme.test no longer works.",
                "Give them this link — it is single-use and expires 2026-12-24T09:30:00Z:",
                "",
                "  http://localhost:5173/accept-invitation?token=secret",
                "",
                "This is the only time it can be read. Only a digest is stored, so it cannot be reprinted — re-run this command to issue another.",
            }));
        });
    }

    [TestCaseSource(nameof(Refusals))]
    public void Should_ExitOneSayingWhy_When_NothingWasIssued(object result, string expected)
    {
        var answer = IssueInvitationCommand.Report((IssueInvitationResult)result, "acme", "ops@acme.test");

        Assert.Multiple(() =>
        {
            Assert.That(answer.ExitCode, Is.EqualTo(OperatorExitCodes.Failed), "a script must not read a refusal as a link");
            Assert.That(answer.Lines[0], Is.EqualTo(expected));
        });
    }

    [Test]
    public async Task Should_RefuseToIssue_When_TheScopeHasNoCompany()
    {
        await using var provider = ProvisioningServices.Build();
        await using var scope = provider.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IssueInvitationService>();

        Assert.ThrowsAsync<CompanyContextMissingException>(() => service.IssueAsync("ops@acme.test", CancellationToken.None));
    }
}
