using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Work;

/// <summary>
/// The annotation upsert where no ported Java test reaches it: the due day, an explicit <c>null</c>, and first writes of one
/// card arriving together (plan 030 B9). The merge is one SQL statement, so only the database can show it.
/// </summary>
[TestFixture]
[Category("DotnetOnly")]
public sealed class CardAnnotationTests : DotnetOnlyTest
{
    private const int TogetherCount = 8;

    private ApiClient api = null!;
    private BoardClient boards = null!;

    [SetUp]
    public async Task SeedAMember()
    {
        var company = await Seed.TrackerCompanyAsync(Cancellation);
        var member = await Seed.TrackerMemberAsync(company, "Nina Notes", Cancellation);
        api = ApiClient.ForHost(App);
        boards = api.Boards(await HostSession.ForAsync(Postgres.OwnerConnectionString, member, company, Cancellation));
    }

    [TearDown]
    public void CloseTheClient() => api.Dispose();

    private Task<CardAnnotation> PutAsync(Guid card, CaseBody body) => boards.AnnotateIssueAsync(card, body, Cancellation);

    private static CaseBody Everything() =>
        new CaseBody().With("note", "ask Mira").With("personalDueDate", "2026-03-10").With("flagged", true);

    [Test]
    public async Task Should_ClearOnlyTheNote_When_ItIsSentAsNull()
    {
        var card = Ids.NewId();
        await PutAsync(card, Everything());

        var merged = await PutAsync(card, new CaseBody().With("note", (string?)null));

        Assert.Multiple(() =>
        {
            Assert.That(merged.Note, Is.Null);
            Assert.That(merged.PersonalDueDate?.ToString("yyyy-MM-dd"), Is.EqualTo("2026-03-10"));
            Assert.That(merged.Flagged, Is.True);
        });
    }

    [Test]
    public async Task Should_KeepTheNoteAndTheFlag_When_OnlyTheDueDayIsSentAsNull()
    {
        var card = Ids.NewId();
        await PutAsync(card, Everything());

        var merged = await PutAsync(card, new CaseBody().With("personalDueDate", (string?)null));

        Assert.Multiple(() =>
        {
            Assert.That(merged.PersonalDueDate, Is.Null);
            Assert.That(merged.Note, Is.EqualTo("ask Mira"));
            Assert.That(merged.Flagged, Is.True);
        });
    }

    [Test]
    public async Task Should_KeepTheFlag_When_ItIsSentAsNull()
    {
        var card = Ids.NewId();
        await PutAsync(card, Everything());

        var merged = await PutAsync(card, new CaseBody().With("flagged", (bool?)null));

        Assert.That(merged.Flagged, Is.True);
    }

    [Test]
    public async Task Should_AnswerEveryFirstWrite_When_TheyArriveTogether()
    {
        var card = Ids.NewId();

        var responses = await Task.WhenAll(Enumerable.Range(0, TogetherCount)
            .Select(_ => boards.AnnotateIssueRawAsync(card, Everything(), Cancellation)));

        Assert.That(responses.Select(response => response.StatusCode), Is.All.EqualTo(HttpStatusCode.OK));
    }
}
