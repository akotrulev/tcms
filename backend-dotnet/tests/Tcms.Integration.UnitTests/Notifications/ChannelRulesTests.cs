using Tcms.Http.Contract;
using Tcms.Integration.Notifications;

namespace Tcms.Integration.UnitTests.Notifications;

/// <summary>What a channel write is refused for, and what a stored channel needs before it can deliver.</summary>
public sealed class ChannelRulesTests
{
    private static NotificationChannelBody Body(
        string? kind = "SLACK",
        string? name = "Releases",
        string? secret = "https://hooks.test/x",
        string[]? recipients = null,
        params string?[] events) =>
        new(kind, name, true, recipients, secret, events.Select(type => new NotificationSubscriptionBody(type, 0)).ToList());

    private static IEnumerable<string> Refused(NotificationChannelBody body, bool creating = true) =>
        NotificationChannelEdit.Validate(body, creating).Keys;

    [TestCase(null)]
    [TestCase("")]
    [TestCase("slack")]
    [TestCase("1")]
    [TestCase("PIGEON")]
    public void Should_RefuseTheKind_When_ItIsNoKindByName(string? kind) =>
        Assert.That(Refused(Body(kind)), Is.EqualTo(new[] { "kind" }));

    [Test]
    public void Should_ReportEveryFieldAtOnce_When_SeveralAreWrong() =>
        Assert.That(
            Refused(Body(name: " ", secret: null, events: ["work.defect_created"])),
            Is.EqualTo(new[] { "name", "secret", "subscriptions" }));

    [Test]
    public void Should_NeedNoSecret_When_EditingAWebhookChannel() =>
        Assert.That(Refused(Body(secret: null), creating: false), Is.Empty);

    [Test]
    public void Should_NeedRecipients_When_TheChannelIsEmail()
    {
        Assert.That(Refused(Body("EMAIL", recipients: [])), Is.EqualTo(new[] { "recipients" }));
        Assert.That(Refused(Body("EMAIL", recipients: null)), Is.EqualTo(new[] { "recipients" }));
        Assert.That(Refused(Body("EMAIL", secret: null, recipients: ["a@b.test"])), Is.Empty);
    }

    [TestCase("review.requested", "review.requested")]
    [TestCase("review.requested", null)]
    public void Should_RefuseTheSubscriptions_When_OneRepeatsOrNamesNothing(string? first, string? second) =>
        Assert.That(Refused(Body(events: [first, second])), Is.EqualTo(new[] { "subscriptions" }));

    [Test]
    public void Should_RefuseTheSubscriptions_When_OneIsNull() =>
        Assert.That(Refused(Body() with { Subscriptions = [null!] }), Is.EqualTo(new[] { "subscriptions" }));

    [Test]
    public void Should_Save_When_NothingIsSubscribed() =>
        Assert.That(Refused(Body() with { Subscriptions = null }), Is.Empty);

    [TestCase("{\"recipients\": [\" a@b.test \", \"\", 7]}", new[] { "a@b.test" })]
    [TestCase("{\"recipients\": \"a@b.test\"}", new string[0])]
    [TestCase("{}", new string[0])]
    public void Should_ReadTrimmedAddresses_When_ReadingAChannelsConfig(string config, string[] expected) =>
        Assert.That(ChannelConfig.RecipientsOf(config), Is.EqualTo(expected));

    [Test]
    public void Should_KeepTheSecretOutOfItsOwnText_When_AConfigOrABodyIsPrinted()
    {
        var config = new ChannelConfig(NotificationChannelKind.SLACK, "https://hooks.test/SeCrEt", []);

        Assert.That($"{config} {Body(secret: "https://hooks.test/SeCrEt")}", Does.Not.Contain("SeCrEt"));
    }
}
