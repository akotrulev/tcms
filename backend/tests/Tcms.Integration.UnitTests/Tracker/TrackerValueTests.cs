using System.Text.Json;
using Tcms.Http.Contract;
using Tcms.Integration.Persistence;
using Tcms.Integration.Tracker;
using BindingRow = Tcms.Integration.Persistence.TrackerBinding;
using IdentityRow = Tcms.Integration.Persistence.TrackerIdentity;

namespace Tcms.Integration.UnitTests.Tracker;

/// <summary>The small rules the services read: how an address, a provider, a setting and an identity's health are decided.</summary>
[TestFixture]
public sealed class TrackerValueTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 19, 10, 0, 0, TimeSpan.Zero);

    [TestCase(" https://acme.atlassian.net/// ", "https://acme.atlassian.net")]
    [TestCase("HTTPS://acme.atlassian.net", "https://acme.atlassian.net")]
    [TestCase("http://acme.atlassian.net/", "http://acme.atlassian.net")]
    [TestCase(null, "")]
    public void Should_SpellAHostOneWay_When_ItIsTyped(string? typed, string stored) =>
        Assert.That(TrackerHost.Normalise(typed), Is.EqualTo(stored));

    [TestCase("JIRA_CLOUD", TrackerProvider.JIRA_CLOUD)]
    [TestCase(" JIRA_DC ", TrackerProvider.JIRA_DC)]
    [TestCase("AZURE_DEVOPS", TrackerProvider.AZURE_DEVOPS)]
    [TestCase("jira_cloud", null)]
    [TestCase("1", null)]
    [TestCase(null, null)]
    public void Should_TakeOnlyAMembersName_When_AProviderIsRead(string? wire, TrackerProvider? provider) =>
        Assert.That(TrackerProviders.Parse(wire), Is.EqualTo(provider));

    [Test]
    public void Should_ReadASettingAsText_When_TheBindingHoldsOne()
    {
        var target = new TrackerBindingTarget(
            Guid.Empty, TrackerProvider.JIRA_CLOUD, "https://a.example", "PAY",
            BindingConfig.Read("""{"issueType":"Task","limit":5,"areaPath":null}"""));

        Assert.Multiple(() =>
        {
            Assert.That(target.Setting("issueType"), Is.EqualTo("Task"));
            Assert.That(target.Setting("limit"), Is.EqualTo("5"));
            Assert.That(target.Setting("areaPath"), Is.Null);
            Assert.That(target.Setting("absent"), Is.Null);
        });
    }

    [Test]
    public void Should_KeepTheKeysAsWritten_When_AConfigIsStored()
    {
        var config = new Dictionary<string, JsonElement> { ["IssueType"] = JsonSerializer.SerializeToElement("Bug") };

        Assert.Multiple(() =>
        {
            Assert.That(BindingConfig.Write(config), Is.EqualTo("""{"IssueType":"Bug"}"""));
            Assert.That(BindingConfig.Write(null), Is.EqualTo("{}"));
        });
    }

    [TestCase(true, null, null, false)]
    [TestCase(false, null, null, true)]
    [TestCase(true, "refused", null, true)]
    [TestCase(true, null, -1, true)]
    [TestCase(true, null, 0, true)]
    [TestCase(true, null, 1, false)]
    public void Should_AskForAttention_When_AConnectionIsDisabledFailingOrExpired(
        bool enabled, string? lastError, int? expiresInHours, bool expected)
    {
        DateTime? expiresAt = expiresInHours is { } hours ? Now.AddHours(hours).UtcDateTime : null;

        Assert.That(IdentityRow.NeedsAttention(enabled, lastError, expiresAt, Now), Is.EqualTo(expected));
    }

    [Test]
    public void Should_ForgetTheOldFailure_When_ATokenIsRotated()
    {
        var identity = IdentityRow.Connect(
            Guid.Empty, Guid.Empty, Guid.Empty, "JIRA_CLOUD", "https://a.example", [1], "…abcd", "me", null, Now);
        identity.RecordCheck("refused", Now);

        identity.Rotate([2], "…efgh", "me", Now.AddDays(1), Now);

        Assert.Multiple(() =>
        {
            Assert.That((identity.LastError, identity.LastCheckedAt, identity.Enabled), Is.EqualTo(((string?)null, (DateTime?)null, true)));
            Assert.That(identity.LockVersion, Is.EqualTo(2));
        });
    }

    [Test]
    public void Should_ReleaseTheKey_When_AFilingFails()
    {
        var attempt = TrackerIssueCreation.Begin(
            Guid.Empty, Guid.Empty, Guid.Empty, Guid.Empty, Guid.Empty, null, "JIRA_CLOUD", "click-1", Now);

        attempt.Failed("down", Now);

        Assert.That((attempt.Status, attempt.IdempotencyKey, attempt.Error), Is.EqualTo(("FAILED", (string?)null, "down")));
    }

    [Test]
    public void Should_ChangeOnlyWhatWasSent_When_ABindingIsPatched()
    {
        var binding = BindingRow.Create(
            Guid.Empty, Guid.Empty, Guid.Empty, "JIRA_CLOUD", "https://a.example", "PAY", "{}", true, true, Guid.Empty, Now);

        binding.Apply(null, null, null, false, Guid.Empty, Now);

        Assert.That(
            (binding.ExternalProject, binding.Config, binding.IsDefault, binding.Enabled, binding.LockVersion),
            Is.EqualTo(("PAY", "{}", true, false, 1L)));
    }

    [Test]
    public void Should_Refuse_When_NoAdapterSupportsAProvider() =>
        Assert.That(
            () => new TrackerAdapters([]).For(TrackerProvider.JIRA_DC),
            Throws.TypeOf<TrackerUnavailableException>().With.Message.Contains("JIRA_DC"));

    [Test]
    public async Task Should_ShowOnlyWhatAPersonIsEntitledTo_When_TheFakeIsSearched()
    {
        var fake = new FakeTrackerAdapter();
        var target = new TrackerBindingTarget(
            Guid.Empty, TrackerProvider.JIRA_DC, "https://a.example", "PAY", BindingConfig.Read("{}"));
        var mine = new TrackerCredential(TrackerProvider.JIRA_DC, "https://a.example", "me", "s");
        var created = await fake.CreateAsync(mine, target, new TrackerDraft("Fix rounding", null, null, null), CancellationToken.None);

        var seen = await fake.SearchAsync(mine, target, "pay-1", 20, CancellationToken.None);
        var unseen = await fake.SearchAsync(mine with { AccountId = "other" }, target, "rounding", 20, CancellationToken.None);
        fake.Reset();

        Assert.Multiple(() =>
        {
            Assert.That(seen, Is.EqualTo(new[] { created }));
            Assert.That(unseen, Is.Empty);
            Assert.That(fake.Calls, Is.Zero);
        });
    }
}
