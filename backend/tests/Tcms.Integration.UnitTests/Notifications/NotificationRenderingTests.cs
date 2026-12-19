using System.Text.Json;
using Microsoft.Extensions.Options;
using MimeKit;
using Tcms.Http.Contract;
using Tcms.Identity;
using Tcms.Integration.Notifications;
using Tcms.Integration.Persistence;
using NotificationSubscription = Tcms.Integration.Persistence.NotificationSubscription;

namespace Tcms.Integration.UnitTests.Notifications;

/// <summary>The Java <c>NotificationRenderingTest</c>: one model, three transports, and the threshold.</summary>
public sealed class NotificationRenderingTests
{
    private static RenderedNotification Failing() => NotificationTexts.RunCompleted(Payloads.Run(), "Online Banking");

    [Test]
    public void Should_PutTheVerdictInTheTitle_When_ARunHasFailures()
    {
        var notice = Failing();
        Assert.Multiple(() =>
        {
            Assert.That(notice.Title, Is.EqualTo("RUN-14 completed — 3 failures"));
            Assert.That(notice.Summary, Is.EqualTo("Regression 4.3"));
            Assert.That(
                notice.Facts.Select(fact => fact.Label),
                Is.EqualTo(new[] { "Project", "Passed", "Failed", "Blocked", "Executions" }));
            Assert.That(notice.Facts.Select(fact => fact.Value), Is.EqualTo(new[] { "Online Banking", "9", "3", "1", "15" }));
        });
    }

    [TestCase(0, "RUN-14 completed — all green")]
    [TestCase(1, "RUN-14 completed — 1 failure")]
    public void Should_UseTheRightPlural_When_CountingFailures(int failed, string title) =>
        Assert.That(NotificationTexts.RunCompleted(Payloads.Run(failed: failed), "Banking").Title, Is.EqualTo(title));

    [Test]
    public void Should_NameNobodyAsSomebody_When_TheAssigneeNoLongerResolves()
    {
        var payload = new ItemAssignedPayload(Payloads.Id, Payloads.Id, "Write the migration", Payloads.Project, Payloads.Id);

        var notice = NotificationTexts.ItemAssigned(payload, "Online Banking", null);

        Assert.Multiple(() =>
        {
            Assert.That(notice.Title, Is.EqualTo("Task assigned to someone who is no longer on the instance"));
            Assert.That(notice.Summary, Is.EqualTo("Write the migration"));
        });
    }

    [Test]
    public void Should_CarryTextAndBlocks_When_PostingToSlack()
    {
        using var body = JsonDocument.Parse(SlackWebhookAdapter.Body(Failing()));
        var root = body.RootElement;
        var blocks = root.GetProperty("blocks");
        Assert.Multiple(() =>
        {
            Assert.That(root.GetProperty("text").GetString(), Is.EqualTo("RUN-14 completed — 3 failures"));
            Assert.That(blocks[0].GetProperty("type").GetString(), Is.EqualTo("header"));
            Assert.That(blocks[0].GetProperty("text").GetProperty("type").GetString(), Is.EqualTo("plain_text"));
            Assert.That(blocks[1].GetProperty("text").GetProperty("text").GetString(), Is.EqualTo("Regression 4.3"));
            Assert.That(blocks[2].GetProperty("fields").GetArrayLength(), Is.EqualTo(5));
            Assert.That(blocks[2].GetProperty("fields")[1].GetProperty("text").GetString(), Is.EqualTo("*Passed*\n9"));
        });
    }

    [TestCase(0, 2)]
    [TestCase(12, 3)]
    public void Should_CapAndOmitTheFields_When_SlackHasNoneOrTooMany(int facts, int blocks)
    {
        var notice = new RenderedNotification(
            "t", "s", Enumerable.Range(0, facts).Select(index => new NotificationFact("l", "v")).ToList());

        using var body = JsonDocument.Parse(SlackWebhookAdapter.Body(notice));
        var served = body.RootElement.GetProperty("blocks");

        Assert.Multiple(() =>
        {
            Assert.That(served.GetArrayLength(), Is.EqualTo(blocks));
            Assert.That(served.EnumerateArray().Skip(2).Sum(block => block.GetProperty("fields").GetArrayLength()), Is.EqualTo(Math.Min(facts, 10)));
        });
    }

    [Test]
    public void Should_StayValidJson_When_UserTextHoldsAQuotationMark()
    {
        using var body = JsonDocument.Parse(SlackWebhookAdapter.Body(new("RUN-1 completed", "Release \"quick\" fix", [])));

        Assert.That(
            body.RootElement.GetProperty("blocks")[1].GetProperty("text").GetProperty("text").GetString(),
            Is.EqualTo("Release \"quick\" fix"));
    }

    [Test]
    public void Should_BeAWellFormedCard_When_PostingToTeams()
    {
        using var body = JsonDocument.Parse(TeamsWebhookAdapter.Body(Failing()));
        var root = body.RootElement;
        var facts = root.GetProperty("sections")[0].GetProperty("facts");
        Assert.Multiple(() =>
        {
            Assert.That(root.GetProperty("@type").GetString(), Is.EqualTo("MessageCard"));
            Assert.That(root.GetProperty("@context").GetString(), Is.EqualTo("https://schema.org/extensions"));
            Assert.That(root.GetProperty("summary").GetString(), Is.EqualTo("RUN-14 completed — 3 failures"));
            Assert.That(root.GetProperty("text").GetString(), Is.EqualTo("Regression 4.3"));
            Assert.That(facts.GetArrayLength(), Is.EqualTo(5));
            Assert.That(facts[1].GetProperty("name").GetString(), Is.EqualTo("Passed"));
            Assert.That(facts[1].GetProperty("value").GetString(), Is.EqualTo("9"));
        });
    }

    [Test]
    public void Should_ComposeBothParts_When_SendingEmail()
    {
        using var message = EmailNotificationAdapter.Compose(Failing(), ["lead@acme.test", "ci@acme.test"], "tcms@localhost");

        Assert.Multiple(() =>
        {
            Assert.That(message.Subject, Is.EqualTo("RUN-14 completed — 3 failures"));
            Assert.That(message.To, Has.Count.EqualTo(2));
            Assert.That(message.TextBody, Does.Contain("Passed: 9"));
            Assert.That(message.HtmlBody, Does.Contain("<li><strong>Passed</strong>: 9</li>"));
        });
    }

    [Test]
    public void Should_EscapeMarkup_When_ARunNameCarriesIt()
    {
        using var message = EmailNotificationAdapter.Compose(new("Done", "<b>now</b>", []), ["a@b.test"], "tcms@localhost");

        Assert.That(message.HtmlBody, Does.Contain("&lt;b&gt;now&lt;/b&gt;").And.Not.Contain("<ul>"));
    }

    [Test]
    public void Should_FailNamingTheKey_When_NoRelayIsConfigured()
    {
        var adapter = new EmailNotificationAdapter(Options.Create(new MailOptions()), Options.Create(new NotificationMailOptions()), TimeProvider.System);

        var failure = Assert.ThrowsAsync<InvalidOperationException>(() => adapter.DeliverAsync(
            new("t", "s", []), new(NotificationChannelKind.EMAIL, null, ["a@b.test"]), CancellationToken.None));

        Assert.That(failure!.Message, Does.Contain("Tcms:Mail:Host"));
    }

    [TestCase(0, 0, true)]
    [TestCase(3, 0, false)]
    [TestCase(3, 2, false)]
    [TestCase(3, 3, true)]
    [TestCase(3, 9, true)]
    [TestCase(3, null, true)]
    public void Should_FilterOnTheFailureCount_When_AThresholdIsSet(int minFailures, int? failures, bool wanted)
    {
        var subscription = NotificationSubscription.Of(Payloads.Id, Payloads.Id, Payloads.Id, "execution.run_completed", minFailures);

        Assert.That(subscription.Wants(failures), Is.EqualTo(wanted));
    }
}
