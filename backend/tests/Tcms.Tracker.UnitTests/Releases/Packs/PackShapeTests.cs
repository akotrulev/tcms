using Tcms.Http.Contract;
using Tcms.Tracker.Releases.Packs;
using DocLinkView = Tcms.Http.Contract.IssueDocLink;
using IssueCommentRow = Tcms.Tracker.Persistence.IssueComment;
using ReleasePackEntryRow = Tcms.Tracker.Persistence.ReleasePackEntry;

namespace Tcms.Tracker.UnitTests.Releases.Packs;

/// <summary>Which issues a part holds, how an entry reads, and where the material's long texts and lists end.</summary>
[TestFixture]
public sealed class PackShapeTests
{
    private static readonly DateTimeOffset Written = new(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid Editor = new("01900000-0000-7000-8000-0000000000b2");

    private static ReleaseContents Split() => PackViews.Contents(
        [
            PackViews.Listed("PAY-1", PackViews.Payments, part: 1), PackViews.Listed("PAY-2", PackViews.Payments, part: 2),
            PackViews.Listed("PAY-3", areaId: null), PackViews.Listed("PAY-4", PackViews.Payments, part: 2),
        ],
        [PackViews.Area(PackViews.Payments, 1), PackViews.Area(PackViews.Payments, 2), PackViews.Area(null, 1)]);

    private static ReleasePackEntryRow Entry(bool hold) =>
        ReleasePackEntryRow.Write(
            Guid.Empty, Guid.Empty, Guid.Empty, Guid.Empty, Guid.Empty, "Open the list.",
            """[{"question":"Which day?","assume":"The 31st."}]""", evidenceOnly: false, noScreen: null, "v1", hold ? Editor : PackViews.Nora.Id,
            hold, Written);

    private static PackEntry Read(ReleasePackEntryRow entry, string currentVersion) =>
        PackReader.EntryOf(
            entry, Written.UtcDateTime.AddMinutes(1), IssueTestState.RETEST, currentVersion,
            new Dictionary<Guid, UserRef> { [PackViews.Nora.Id] = PackViews.Nora, [Editor] = PackViews.Nora with { Id = Editor } });

    private static DocLinkView Link(IssueDocLinkTargetKind kind, string? url, string? excerpt = null, string? title = "Refunds") =>
        new(excerpt, null, url, Guid.Empty, null, kind == IssueDocLinkTargetKind.DOC_BLOCK ? "DOC-7" : null, title,
            IssueDocLinkRelationship.VERIFIES, false, kind);

    [Test]
    public void Should_HoldThePartsIssuesInOrder_When_TheAreaIsSplit()
    {
        var part = PackPart.Of(Split(), PackViews.Payments, 2);

        Assert.That(part, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(part!.Issues.Select(issue => issue.Key), Is.EqualTo(new[] { "PAY-2", "PAY-4" }));
            Assert.That(part.Parts, Is.EqualTo(2));
            Assert.That(part.AreaName, Is.EqualTo("Payments"));
        });
    }

    [Test]
    public void Should_HaveNoName_When_ThePartIsOfNoArea()
    {
        var part = PackPart.Of(Split(), null, 1);

        Assert.That((part?.AreaName, part?.Parts), Is.EqualTo(((string?)null, (int?)1)));
    }

    [TestCase(3)]
    [TestCase(0)]
    public void Should_FindNoPart_When_TheReleaseDoesNotHaveIt(int number) =>
        Assert.That(PackPart.Of(Split(), PackViews.Payments, number), Is.Null);

    [Test]
    public void Should_ReadAsDraftedAndUnchanged_When_ATokenWroteItFromTheCurrentMaterial()
    {
        var read = Read(Entry(hold: false), "v1");

        Assert.Multiple(() =>
        {
            Assert.That((read.Held, read.EditedBy, read.ChangedSince, read.RedraftRequested), Is.EqualTo((false, (UserRef?)null, false, false)));
            Assert.That(read.WrittenBy, Is.EqualTo(PackViews.Nora));
            Assert.That(read.WrittenAt, Is.EqualTo(Written));
            Assert.That(read.BeforeFix, Is.True);
            Assert.That(read.Questions.Select(open => (open.Question, open.Assume)), Is.EqualTo(new[] { ("Which day?", "The 31st.") }));
        });
    }

    [Test]
    public void Should_ReadAsHeldAndChanged_When_APersonWroteItFromOtherMaterial()
    {
        var read = Read(Entry(hold: true), "v2");

        Assert.That((read.Held, read.EditedBy?.Id, read.ChangedSince), Is.EqualTo((true, (Guid?)Editor, true)));
    }

    [Test]
    public void Should_BumpTheVersionAndReleaseTheHold_When_ATokenRewritesAnEntry()
    {
        var entry = Entry(hold: true);

        entry.Rewrite("Two.", "[]", evidenceOnly: true, noScreen: null, "v2", PackViews.Nora.Id, hold: false, Written.AddMinutes(5));

        Assert.That(
            (entry.LockVersion, entry.Body, entry.EditedById, entry.RedraftRequestedAt, entry.EvidenceOnly),
            Is.EqualTo((1L, "Two.", (Guid?)null, (DateTime?)null, true)));
    }

    [Test]
    public void Should_RefuseToRead_When_TheQuestionsColumnHoldsAnotherShape() =>
        Assert.That(() => QuestionsColumn.Parse("{}"), Throws.InvalidOperationException);

    [Test]
    public void Should_NameProductPagesAndAddresses_When_LinksAreListed()
    {
        var specs = PackMaterialReader.SpecsOf(
            [
                Link(IssueDocLinkTargetKind.DOC_BLOCK, null, new string('e', 2_500)),
                Link(IssueDocLinkTargetKind.EXTERNAL_URL, "https://example.test/a", title: null),
                Link(IssueDocLinkTargetKind.EXTERNAL_GIT, null),
            ]);

        Assert.That(
            specs.Select(spec => (spec.PageKey, spec.Title, spec.Excerpt?.Length, spec.Url)),
            Is.EqualTo(new[]
            {
                ((string?)"DOC-7", "Refunds", (int?)2_000, (string?)null),
                (null, "https://example.test/a", null, "https://example.test/a"),
            }));
    }

    [Test]
    public void Should_NameAtMostTenLinks_When_ThereAreMore() =>
        Assert.That(
            PackMaterialReader.SpecsOf(Enumerable.Repeat(Link(IssueDocLinkTargetKind.DOC_BLOCK, null), 11)),
            Has.Count.EqualTo(10));

    [Test]
    public void Should_KeepTheNewestThirtyOldestFirstAndCut_When_ThereAreMoreComments()
    {
        var comments = Enumerable.Range(1, 31)
            .Select(number => IssueCommentRow.Write(
                Guid.Empty, Guid.Empty, Guid.Empty, $"{number:D2}{new string('c', 2_500)}", PackViews.Nora.Id,
                Written.AddMinutes(number)))
            .ToList();

        var read = PackMaterialReader.CommentsOf(
            comments, new Dictionary<Guid, UserRef> { [PackViews.Nora.Id] = PackViews.Nora });

        Assert.Multiple(() =>
        {
            Assert.That(read, Has.Count.EqualTo(30));
            Assert.That(read[0].Body, Does.StartWith("02"));
            Assert.That(read[^1].Body, Does.StartWith("31"));
            Assert.That(read.Select(comment => comment.Body.Length), Is.All.EqualTo(2_000));
            Assert.That(read[0].Author, Is.EqualTo(PackViews.Nora));
        });
    }
}
