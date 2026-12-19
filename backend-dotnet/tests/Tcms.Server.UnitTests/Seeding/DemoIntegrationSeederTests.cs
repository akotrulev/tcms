using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Tcms.Identity;
using Tcms.Integration.Notifications;
using Tcms.Server.Seeding;
using ChannelView = Tcms.Http.Contract.NotificationChannel;
using IssuedView = Tcms.Http.Contract.IssuedApiToken;

namespace Tcms.Server.UnitTests.Seeding;

[TestFixture]
public sealed class DemoIntegrationSeederTests
{
    private INotificationChannelService channels = null!;
    private IApiTokenService tokens = null!;
    private DemoSeedReport report = null!;
    private DemoIntegrationSeeder seeder = null!;

    [SetUp]
    public void SetUp()
    {
        channels = Substitute.For<INotificationChannelService>();
        tokens = Substitute.For<IApiTokenService>();
        report = new DemoSeedReport();
        seeder = new DemoIntegrationSeeder(channels, tokens, Fixed.MidDecember, NullLogger<DemoIntegrationSeeder>.Instance);
        channels.CreateAsync(default, default, default!, default)
            .ReturnsForAnyArgs(new NotificationChannelWrite.Saved(Views.Of<ChannelView>(new { }), true));
        tokens.IssueAsync(default, default!, default)
            .ReturnsForAnyArgs(new ApiTokenOutcome.Issued(Views.Of<IssuedView>(new { })));
    }

    [Test]
    public async Task Should_ReportTwoChannels_When_BothLand()
    {
        await ChannelsAsync();

        Assert.That(report.Render(), Does.Contain("2 notification channels and their subscriptions"));
    }

    [Test]
    public async Task Should_ReportOneChannel_When_TheOtherIsInvalid()
    {
        channels.CreateAsync(default, default, default!, default).ReturnsForAnyArgs(
            new NotificationChannelWrite.Saved(Views.Of<ChannelView>(new { }), true),
            new NotificationChannelWrite.Invalid(new Dictionary<string, IReadOnlyList<string>>()));

        await ChannelsAsync();

        Assert.Multiple(() =>
        {
            Assert.That(report.IsComplete, Is.True);
            Assert.That(report.Render(), Does.Contain("1 notification channel and"));
        });
    }

    [Test]
    public async Task Should_RefuseAndReportNoLine_When_AChannelIsForbidden()
    {
        channels.CreateAsync(default, default, default!, default).ReturnsForAnyArgs(new NotificationChannelWrite.Forbidden());

        await ChannelsAsync();

        Assert.That(
            report.Render(),
            Does.Contain("Channel '#quality-alerts' was refused: Forbidden").And.Not.Contain("notification channel"));
    }

    [Test]
    public async Task Should_GiveOnlyTheAgentTokenAnExpiry_When_Issuing()
    {
        await TokensAsync();

        await tokens.Received(1).IssueAsync(
            Ids.Of("admin"), Arg.Is<ApiTokenRequest>(request => request.ExpiresAt == null), Arg.Any<CancellationToken>());
        await tokens.Received(1).IssueAsync(
            Ids.Of("admin"),
            Arg.Is<ApiTokenRequest>(request => request.ExpiresAt == Fixed.MidDecember.GetUtcNow().AddDays(90)),
            Arg.Any<CancellationToken>());
        Assert.That(report.IsComplete, Is.True);
    }

    [Test]
    public async Task Should_RefuseWithTheFields_When_ATokenIsNotIssued()
    {
        tokens.IssueAsync(default, default!, default).ReturnsForAnyArgs(
            new ApiTokenOutcome.Invalid(new Dictionary<string, IReadOnlyList<string>> { ["name"] = ["taken"] }),
            new ApiTokenOutcome.Forbidden());

        await TokensAsync();

        Assert.That(
            report.Render(),
            Does.Contain("Token 'Nightly CI' was refused: Invalid {name=[taken]}")
                .And.Contain("Token 'Case-drafting agent' was refused: Forbidden"));
    }

    private Task ChannelsAsync() =>
        seeder.ChannelsAsync(Fixed.Cast, Fixed.Project, report, "label", CancellationToken.None);

    private Task TokensAsync() => seeder.TokensAsync(Fixed.Cast, Fixed.Project, report, "label", CancellationToken.None);
}
