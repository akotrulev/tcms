using System.Text.Json;

namespace Tcms.Project.UnitTests;

/// <summary>The settings PUT's checks: a whole document whose peer count and mode are required and whose flags default off.</summary>
[TestFixture]
public sealed class SettingsEditTests
{
    private static readonly AreaLimitEdit KeptLimit = new(false, null);

    private static ProjectSettingsBody Body(int? peers = 0, string? mode = "RETAIN", bool? trackTime = null) =>
        new(null, null, null, null, peers, null, mode, null, null, trackTime);

    private static ProjectSettingsBody Limited(string json) =>
        Body() with { ReleaseAreaLimit = JsonSerializer.Deserialize<JsonElement>(json) };

    private static IReadOnlyDictionary<string, IReadOnlyList<string>> ErrorsOf(SettingsEdit.Outcome outcome) =>
        outcome is SettingsEdit.Outcome.Invalid invalid ? invalid.Errors : throw new AssertionException($"valid: {outcome}");

    [Test]
    public void Should_ReadAbsentFlagsAsOffAndTimeAsOn_When_OnlyTheRequiredFieldsAreSent()
    {
        var outcome = SettingsEdit.Validate(Body());

        Assert.That(outcome, Is.EqualTo(new SettingsEdit.Outcome.Valid(new SettingsEdit(
            new ReviewSettings(false, false, false, false, 0, false, EditAfterApprovalMode.Retain, false, false), true, KeptLimit))));
    }

    [Test]
    public void Should_CarryEveryFlag_When_EveryFlagIsSent()
    {
        var outcome = SettingsEdit.Validate(new ProjectSettingsBody(true, true, true, true, 20, true, "re_review", true, true, false));

        Assert.That(outcome, Is.EqualTo(new SettingsEdit.Outcome.Valid(new SettingsEdit(
            new ReviewSettings(true, true, true, true, 20, true, EditAfterApprovalMode.ReReview, true, true), false, KeptLimit))));
    }

    [TestCase("null", null)]
    [TestCase("1", 1)]
    [TestCase("100", 100)]
    public void Should_StoreTheLimit_When_ItIsSent(string json, int? stored)
    {
        var outcome = SettingsEdit.Validate(Limited(json));

        Assert.That(((SettingsEdit.Outcome.Valid)outcome).Edit.Limit, Is.EqualTo(new AreaLimitEdit(true, (short?)stored)));
    }

    [TestCase("0")]
    [TestCase("101")]
    [TestCase("2.5")]
    [TestCase("\"9\"")]
    public void Should_RefuseTheLimit_When_ItIsNotAWholeNumberInRange(string json) =>
        Assert.That(ErrorsOf(SettingsEdit.Validate(Limited(json))).Keys, Is.EqualTo(new[] { "releaseAreaLimit" }));

    [Test]
    public void Should_FileTheWholeDocument_When_NoBodyIsSent() =>
        Assert.That(ErrorsOf(SettingsEdit.Validate(null)).Keys, Is.EqualTo(new[] { "settings" }));

    [TestCase(-1)]
    [TestCase(21)]
    public void Should_RefuseThePeerCount_When_ItIsOutOfRange(int peers) =>
        Assert.That(
            ErrorsOf(SettingsEdit.Validate(Body(peers)))["requiredPeerReviews"],
            Is.EqualTo(new[] { "Required peer reviews must be between 0 and 20." }));

    [Test]
    public void Should_FileBothRequiredFields_When_BothAreAbsent() =>
        Assert.That(ErrorsOf(SettingsEdit.Validate(Body(null, null))).Keys, Is.EqualTo(new[] { "editAfterApproval", "requiredPeerReviews" }));

    [Test]
    public void Should_RefuseTheMode_When_ItIsUnknownButThePeerCountIsFine() =>
        Assert.That(ErrorsOf(SettingsEdit.Validate(Body(2, "DEMOTE"))).Keys, Is.EqualTo(new[] { "editAfterApproval" }));
}
