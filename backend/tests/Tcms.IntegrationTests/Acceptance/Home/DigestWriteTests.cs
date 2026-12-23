using System.Globalization;
using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Home;

/// <summary>
/// <c>writeDigest</c> and the digests <c>getActivity</c> serves (plan 049 Q4): who the digest was paid by, one per project, plain
/// text of 1 to 2 000 characters with its period and time, hidden after 7 days (AC22), and written by the server agent's or the
/// in-app assistant's credential only (AC23). Every expected value is a literal of TD2's cases.
/// </summary>
public sealed class DigestWriteTests : ShareTest
{
    private static DateTimeOffset PeriodStart => Utc(2026, 12, 16);

    private static DateTimeOffset StartOfRun => Utc(2026, 12, 16, 9);

    private static IEnumerable<TestCaseData> AcceptedBodies()
    {
        yield return new TestCaseData("a", "a").SetArgDisplayNames("1 character");
        yield return new TestCaseData(new string('a', 2000), new string('a', 2000)).SetArgDisplayNames("2000 characters");
        yield return new TestCaseData($"  {new string('a', 2000)}\n  ", new string('a', 2000))
            .SetArgDisplayNames("2000 characters wrapped in blanks");
    }

    private static IEnumerable<TestCaseData> RefusedBodies()
    {
        yield return new TestCaseData(string.Empty).SetArgDisplayNames("empty");
        yield return new TestCaseData("   ").SetArgDisplayNames("three blanks");
        yield return new TestCaseData(new string('a', 2001)).SetArgDisplayNames("2001 characters");
    }

    // ---- who paid, and who reads ----

    [Test, Category("AC22"), Category("TP-072")]
    public async Task Should_KeepTheTrimmedBodyAsThePersons_AndShowItToEveryoneOnTheProject()
    {
        var assistant = new ShareClient(Ai, await InAppTokenAsync(Nora, World.Alpha));

        var written = await assistant.WriteDigestAsync(
            World.Alpha,
            ShareBodies.Digest("  HM-1 was finished.  ", PeriodStart, StartOfRun),
            HttpStatusCode.OK,
            Cancellation);
        var member = await (await ShareClientOfAsync(World.Milo)).DigestsAsync(Cancellation);
        var manager = await (await ShareClientOfAsync(World.Mara)).DigestsAsync(Cancellation);

        Assert.That(member, Has.Count.EqualTo(1));
        Assert.That(manager.Select(digest => digest.Body), Is.EqualTo(new[] { "HM-1 was finished." }));
        var shown = member[0];
        Assert.Multiple(() =>
        {
            Assert.That(written.Body, Is.EqualTo("HM-1 was finished."));
            Assert.That(written.Payer, Is.EqualTo(DigestPayer.PERSON));
            Assert.That(written.WrittenBy?.Id, Is.EqualTo(Nora));
            Assert.That(written.ProjectId, Is.EqualTo(World.Alpha));
            Assert.That(written.ProjectKey, Is.EqualTo("ALP"));
            Assert.That(written.PeriodFrom, Is.EqualTo(PeriodStart));
            Assert.That(written.PeriodTo, Is.EqualTo(StartOfRun));
            Assert.That(written.WrittenAt, Is.EqualTo(StartOfRun));
            Assert.That(shown.ProjectId, Is.EqualTo(World.Alpha));
            Assert.That(shown.Body, Is.EqualTo("HM-1 was finished."));
            Assert.That(shown.PeriodFrom, Is.EqualTo(PeriodStart));
            Assert.That(shown.PeriodTo, Is.EqualTo(StartOfRun));
            Assert.That(shown.WrittenAt, Is.EqualTo(StartOfRun));
            Assert.That(shown.Payer, Is.EqualTo(DigestPayer.PERSON));
            Assert.That(shown.WrittenBy?.Id, Is.EqualTo(Nora));
        });
    }

    [Test, Category("AC22"), Category("TP-073")]
    public async Task Should_MarkItAsPaidByTheServerAgent_When_ItsJobCredentialWritesIt()
    {
        var agent = new ShareClient(Ai, await AgentCredentialAsync());

        var written = await agent.WriteDigestAsync(
            World.Alpha, ShareBodies.Digest("HM-1 was finished.", PeriodStart, Now), HttpStatusCode.OK, Cancellation);
        var shown = await (await ShareClientOfAsync(World.Milo)).DigestsAsync(Cancellation);

        Assert.That(written.Payer, Is.EqualTo(DigestPayer.SERVER_AGENT));
        Assert.That(
            shown.Select(digest => (digest.Body, digest.Payer)),
            Is.EqualTo(new[] { ("HM-1 was finished.", DigestPayer.SERVER_AGENT) }));
    }

    // ---- one per project, for 7 days ----

    [Test, Category("AC22"), Category("TP-074")]
    public async Task Should_ReplaceTheDigestWithTheNextOne()
    {
        var assistant = new ShareClient(Ai, await InAppTokenAsync(Nora, World.Alpha));
        await assistant.WriteDigestAsync(
            World.Alpha, ShareBodies.Digest("First.", PeriodStart, Now), HttpStatusCode.OK, Cancellation);
        At(Utc(2026, 12, 16, 9, 1));
        await assistant.WriteDigestAsync(
            World.Alpha, ShareBodies.Digest("Second.", PeriodStart, Now), HttpStatusCode.OK, Cancellation);

        var shown = await (await ShareClientOfAsync(World.Milo)).DigestsAsync(Cancellation);

        Assert.That(
            shown.Select(digest => (digest.Body, digest.WrittenAt)),
            Is.EqualTo(new[] { ("Second.", Utc(2026, 12, 16, 9, 1)) }));
    }

    [Test, Category("AC22"), Category("TP-074")]
    public async Task Should_KeepTheOldDigest_When_ALaterDigestJobFails()
    {
        var assistant = new ShareClient(Ai, await InAppTokenAsync(Nora, World.Alpha));
        await assistant.WriteDigestAsync(
            World.Alpha, ShareBodies.Digest("First.", PeriodStart, Now), HttpStatusCode.OK, Cancellation);
        At(Utc(2026, 12, 16, 9, 1));
        await JobAsync(World.Alpha, Due() with { Kind = "digest.write", Status = "FAILED" });

        var shown = await (await ShareClientOfAsync(World.Milo)).DigestsAsync(Cancellation);

        Assert.That(
            shown.Select(digest => (digest.Body, digest.WrittenAt)), Is.EqualTo(new[] { ("First.", StartOfRun) }));
    }

    [Category("AC22"), Category("TP-075")]
    [TestCase("2026-12-23T06:00:00Z", 1)]
    [TestCase("2026-12-23T12:00:00Z", 0)]
    public async Task Should_ServeADigestShortOf7DaysOldAndNotOnePastThem(string now, int served)
    {
        var assistant = new ShareClient(Ai, await InAppTokenAsync(Nora, World.Alpha));
        await assistant.WriteDigestAsync(
            World.Alpha, ShareBodies.Digest("Week old.", PeriodStart, Now), HttpStatusCode.OK, Cancellation);
        At(DateTimeOffset.Parse(now, CultureInfo.InvariantCulture));

        var shown = await (await ShareClientOfAsync(World.Milo)).DigestsAsync(Cancellation);

        Assert.That(shown, Has.Count.EqualTo(served));
    }

    // ---- plain text, 1 to 2 000 characters, a period ----

    [Test, Category("AC22"), Category("TP-076")]
    public async Task Should_KeepMarkupAndLinksAsTheCharactersSent()
    {
        const string Markup = "**Done** <b>x</b> [link](http://example.test) HM-1";
        var assistant = new ShareClient(Ai, await InAppTokenAsync(Nora, World.Alpha));

        var written = await assistant.WriteDigestAsync(
            World.Alpha, ShareBodies.Digest(Markup, PeriodStart, Now), HttpStatusCode.OK, Cancellation);
        var shown = await (await ShareClientOfAsync(World.Milo)).DigestsAsync(Cancellation);

        Assert.That(written.Body, Is.EqualTo(Markup));
        Assert.That(shown.Select(digest => digest.Body), Is.EqualTo(new[] { Markup }));
    }

    [Category("AC22"), Category("TP-077")]
    [TestCaseSource(nameof(AcceptedBodies))]
    public async Task Should_AcceptABodyOf1To2000CharactersAfterTrimming(string sent, string stored)
    {
        var assistant = new ShareClient(Ai, await InAppTokenAsync(Nora, World.Alpha));

        var written = await assistant.WriteDigestAsync(
            World.Alpha, ShareBodies.Digest(sent, PeriodStart, Now), HttpStatusCode.OK, Cancellation);

        Assert.That(written.Body, Is.EqualTo(stored));
    }

    [Category("AC22"), Category("TP-077")]
    [TestCaseSource(nameof(RefusedBodies))]
    public async Task Should_RefuseAnEmptyBlankOrOverlongBody_AndKeepTheStoredDigest(string sent)
    {
        var assistant = new ShareClient(Ai, await InAppTokenAsync(Nora, World.Alpha));
        await assistant.WriteDigestAsync(
            World.Alpha, ShareBodies.Digest("Old digest.", PeriodStart, Now), HttpStatusCode.OK, Cancellation);

        var response = await assistant.WriteDigestRawAsync(
            World.Alpha, ShareBodies.Digest(sent, PeriodStart, Now), Cancellation);
        var shown = await (await ShareClientOfAsync(World.Milo)).DigestsAsync(Cancellation);

        Expect(response, HttpStatusCode.BadRequest);
        Assert.That(ApiClient.ErrorFields(response), Does.Contain("body"));
        Assert.That(shown.Select(digest => digest.Body), Is.EqualTo(new[] { "Old digest." }));
    }

    [Category("AC22"), Category("TP-078")]
    [TestCase("2026-12-16T09:00:00Z", "2026-12-16T09:00:00Z")]
    [TestCase("2026-12-16T09:00:00Z", "2026-12-16T08:00:00Z")]
    [TestCase("2026-12-16T00:00:00Z", "2026-12-16T09:00:01Z")]
    public async Task Should_RefuseAPeriodThatDoesNotStartBeforeItEnds_OrEndsAfterNow(string from, string to)
    {
        var assistant = new ShareClient(Ai, await InAppTokenAsync(Nora, World.Alpha));
        var body = ShareBodies.Digest(
            "HM-1 was finished.",
            DateTimeOffset.Parse(from, CultureInfo.InvariantCulture),
            DateTimeOffset.Parse(to, CultureInfo.InvariantCulture));

        var response = await assistant.WriteDigestRawAsync(World.Alpha, body, Cancellation);
        var shown = await (await ShareClientOfAsync(World.Milo)).DigestsAsync(Cancellation);

        Expect(response, HttpStatusCode.BadRequest);
        Assert.That(ApiClient.ErrorFields(response), Is.Not.Empty);
        Assert.That(shown, Is.Empty);
    }

    [Test, Category("AC22"), Category("TP-078")]
    public async Task Should_AcceptAPeriodThatEndsNow()
    {
        var assistant = new ShareClient(Ai, await InAppTokenAsync(Nora, World.Alpha));

        var written = await assistant.WriteDigestAsync(
            World.Alpha, ShareBodies.Digest("HM-1 was finished.", PeriodStart, StartOfRun), HttpStatusCode.OK, Cancellation);

        Assert.That(written.PeriodTo, Is.EqualTo(StartOfRun));
    }

    // ---- who cannot write ----

    [Category("AC23"), Category("TP-079")]
    [TestCase("a session")]
    [TestCase("a person's token")]
    [TestCase("an outside assistant")]
    [TestCase("CI")]
    public async Task Should_RefuseAWriterThatIsNotAnAiCredential_AndReplaceNothing(string writer)
    {
        var assistant = new ShareClient(Ai, await InAppTokenAsync(Nora, World.Alpha));
        await assistant.WriteDigestAsync(
            World.Alpha, ShareBodies.Digest("Old digest.", PeriodStart, Now), HttpStatusCode.OK, Cancellation);
        At(Utc(2026, 12, 16, 9, 1));
        var refused = new ShareClient(Ai, await PersonOrOutsiderTokenAsync(writer));

        var response = await refused.WriteDigestRawAsync(
            World.Alpha, ShareBodies.Digest("New digest.", PeriodStart, Now), Cancellation);
        var shown = await (await ShareClientOfAsync(World.Milo)).DigestsAsync(Cancellation);

        Expect(response, HttpStatusCode.Forbidden);
        Assert.That(ApiClient.Deserialize<Problem>(response).Type, Is.EqualTo("ai-credential-required"), response.Content);
        Assert.That(
            shown.Select(digest => (digest.Body, digest.WrittenAt)), Is.EqualTo(new[] { ("Old digest.", StartOfRun) }));
    }

    [Test, Category("AC23"), Category("TP-080")]
    public async Task Should_AnswerNotFound_When_AnAiCredentialWritesAnotherProjectsDigest()
    {
        var agent = new ShareClient(Ai, await AgentCredentialAsync());
        var body = ShareBodies.Digest("Not yours.", PeriodStart, Now);

        var sibling = await agent.WriteDigestRawAsync(World.Beta, body, Cancellation);
        var foreign = await agent.WriteDigestRawAsync(World.UmbraProject, body, Cancellation);
        var ofBeta = await (await ShareClientOfAsync(ManagerOf(World.Beta))).DigestsAsync(Cancellation);
        var ofUmbra = await (await ShareClientOfAsync(ManagerOf(World.UmbraProject))).DigestsAsync(Cancellation);

        Expect(sibling, HttpStatusCode.NotFound);
        Expect(foreign, HttpStatusCode.NotFound);
        Assert.Multiple(() =>
        {
            Assert.That(ofBeta, Is.Empty);
            Assert.That(ofUmbra, Is.Empty);
        });
    }

    [Test, Category("AC23"), Category("TP-079")]
    public async Task Should_AnswerUnauthorized_When_ADigestIsWrittenWithNoCredential()
    {
        RestResponse response = await new ShareClient(Ai, string.Empty).WriteDigestRawAsync(
            World.Alpha, ShareBodies.Digest("Anonymous.", PeriodStart, Now), Cancellation);

        Expect(response, HttpStatusCode.Unauthorized);
    }
}
