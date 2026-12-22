using Tcms.Tracker.Releases.Packs;

namespace Tcms.Tracker.UnitTests.Releases.Packs;

/// <summary>Plan 044 §2: what makes an entry say that its issue changed, and what does not.</summary>
[TestFixture]
public sealed class MaterialVersionTests
{
    private static readonly Guid FirstId = new("01900000-0000-7000-8000-000000000001");
    private static readonly Guid SecondId = new("01900000-0000-7000-8000-000000000002");
    private static readonly DateTime Edited = new(2026, 12, 20, 9, 0, 0, DateTimeKind.Utc);

    private static readonly MaterialSource Source = new(
        "Refund a card payment",
        "Support refunds a card payment.",
        ["A refund above 500.00 EUR needs a second approver.", "A refund is refused 31 days after payment."],
        [new MaterialComment(FirstId, null), new MaterialComment(SecondId, null)],
        [new MaterialTask("Refund endpoint", "POST /refunds.")],
        ["Partial refunds are allowed.", "Refunds go to the card."],
        null);

    private static IEnumerable<TestCaseData> Changes()
    {
        yield return Change("the title", Source with { Title = "Refund a payment" });
        yield return Change("the description", Source with { Description = "Support refunds a payment." });
        yield return Change("a criterion edited", Source with { Criteria = [Source.Criteria[0], "Refused after 30 days."] });
        yield return Change("a criterion added", Source with { Criteria = [.. Source.Criteria, "Refused twice."] });
        yield return Change("a comment added", Source with { Comments = [.. Source.Comments, new MaterialComment(Guid.Empty, null)] });
        yield return Change("a comment removed", Source with { Comments = [Source.Comments[0]] });
        yield return Change(
            "a comment edited", Source with { Comments = [Source.Comments[0], Source.Comments[1] with { EditedAt = Edited }] });
        yield return Change("a task retitled", Source with { Tasks = [Source.Tasks[0] with { Title = "Refund route" }] });
        yield return Change("a task redescribed", Source with { Tasks = [Source.Tasks[0] with { Description = "PUT /refunds." }] });
        yield return Change("an excerpt", Source with { Excerpts = [Source.Excerpts[0], "Refunds go to the bank."] });
        yield return Change("a failed verdict", Source with { FailedVerdictId = FirstId });
    }

    private static TestCaseData Change(string what, MaterialSource changed) =>
        new TestCaseData(changed).SetArgDisplayNames(what);

    [TestCaseSource(nameof(Changes))]
    public void Should_GiveAnotherVersion_When_WhatAnEntryIsWrittenFromChanges(object changed) =>
        Assert.That(MaterialVersion.Of((MaterialSource)changed), Is.Not.EqualTo(MaterialVersion.Of(Source)));

    [Test]
    public void Should_GiveTheSameVersion_When_OnlyTheOrderOfCommentsAndExcerptsDiffers()
    {
        var reordered = Source with
        {
            Comments = [Source.Comments[1], Source.Comments[0]],
            Excerpts = [Source.Excerpts[1], null, "  ", Source.Excerpts[0]],
        };

        Assert.That(MaterialVersion.Of(reordered), Is.EqualTo(MaterialVersion.Of(Source)));
    }

    [Test]
    public void Should_GiveTheSameVersion_When_AMissingDescriptionBecomesAnEmptyOne()
    {
        var missing = Source with { Description = null, Tasks = [Source.Tasks[0] with { Description = null }] };
        var empty = Source with { Description = string.Empty, Tasks = [Source.Tasks[0] with { Description = string.Empty }] };

        Assert.That(MaterialVersion.Of(missing), Is.EqualTo(MaterialVersion.Of(empty)));
    }

    [Test]
    public void Should_BeAHexDigest_When_Computed() => Assert.That(MaterialVersion.Of(Source), Does.Match("^[0-9a-f]{64}$"));
}
