using System.Globalization;
using System.Net;
using Tcms.IntegrationTests.Acceptance.Cut;

namespace Tcms.IntegrationTests.Acceptance.Needs;

/// <summary>
/// Several releases cut in one confirmation (spec <c>docs/specs/2026-12-20-issues-that-ship-together-design.md</c>, AC9, AC10 and the server
/// half of AC15): all of them are cut, or none.
/// </summary>
public sealed class JointCutTests : JointTest
{
    [Test, Category("AC9"), Category("TP-033")]
    public async Task Should_CutEveryReleaseWithItsOwnChoices_When_ThreeStacksAreConfirmedAtOnce()
    {
        var web = await TaskInAsync(Frontend, "Web: refund button");
        var webHeld = await TaskInAsync(Frontend, "Web: export button");
        var apiHeld = await TaskInAsync(Backend, "API: order history");
        var api = await TaskInAsync(Backend, "API: refunds");
        var app = await TaskInAsync(Mobile, "App: order history");
        var appHeld = await TaskInAsync(Mobile, "App: icons");
        await NeedAsync(web, api);
        await NeedAsync(api, app);
        var seenFrontend = await SeenAsync(Frontend);
        var seenBackend = await SeenAsync(Backend);
        var seenMobile = await SeenAsync(Mobile);

        var result = await ManagerCuts.CutAsync(
            Frontend.Release,
            CutBodies.Of(seenFrontend, [webHeld], "3.4.0", "2027-02-01").With(
                "also",
                new[]
                {
                    JointBodies.Also(Mobile.Release, seenMobile, [appHeld], "2.0.0", "2027-03-01"),
                    JointBodies.Also(Backend.Release, seenBackend, [apiHeld]),
                }),
            Cancellation);

        var lines = await ReleaseLinesAsync();
        var held = new[] { await PlacementAsync(webHeld), await PlacementAsync(appHeld), await PlacementAsync(apiHeld) };
        Assert.Multiple(() =>
        {
            Assert.That(
                lines,
                Is.EqualTo(new[]
                {
                    "Backend 2.5.0 CUT", "Backend 2.6.0 OPEN", "Frontend 3.1.0 CUT", "Frontend 3.4.0 OPEN", "Main 1.0.0 OPEN",
                    "Mobile 1.4.0 CUT", "Mobile 2.0.0 OPEN",
                }));
            Assert.That(Keys(result.Contents), Is.EqualTo(new[] { web }));
            Assert.That(result.Next.Version, Is.EqualTo("3.4.0"));
            Assert.That(result.Next.TargetDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), Is.EqualTo("2027-02-01"));
            Assert.That(
                result.Also.Select(added => (
                    added.Contents.StackName,
                    added.Next.Version,
                    added.Next.TargetDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))),
                Is.EqualTo(new[] { ("Mobile", "2.0.0", "2027-03-01"), ("Backend", "2.6.0", (string?)null) }));
            Assert.That(result.Also.Select(added => Keys(added.Contents)), Is.EqualTo(new[] { new[] { app }, new[] { api } }));
            Assert.That(
                held.Select(placement => placement.ReleaseId),
                Is.EqualTo(new Guid?[] { result.Next.Id, result.Also.First().Next.Id, result.Also.Last().Next.Id }));
        });
    }

    [Test, Category("AC9"), Category("TP-034"), Category("TP-035"), Category("TP-036"), Category("TP-037"), Category("TP-038")]
    public async Task Should_CutNothing_When_OneReleaseOfTheSetRefuses()
    {
        var web = await TaskInAsync(Frontend, "Web: refund button");
        var apiHistory = await TaskInAsync(Backend, "API: order history");
        var apiRefunds = await TaskInAsync(Backend, "API: refunds");
        await TaskInAsync(Mobile, "App: order history");
        var seenFrontend = await SeenAsync(Frontend);
        var seenBackend = await SeenAsync(Backend);
        var seenMobile = await SeenAsync(Mobile);
        var backendAsShown = JointBodies.Also(Backend.Release, seenBackend);
        var mobileAsShown = JointBodies.Also(Mobile.Release, seenMobile);
        var asShown = JointBodies.Cut(seenFrontend).With("also", new[] { backendAsShown, mobileAsShown });

        var taken = await ManagerCuts.CutRawAsync(
            Frontend.Release,
            JointBodies.Cut(seenFrontend).With(
                "also", new[] { backendAsShown, JointBodies.Also(Mobile.Release, seenMobile, nextVersion: "1.4.0") }),
            Cancellation);
        var empty = await ManagerCuts.CutRawAsync(
            Frontend.Release,
            JointBodies.Cut(seenFrontend).With(
                "also", new[] { JointBodies.Also(Backend.Release, seenBackend, [apiHistory, apiRefunds]), mobileAsShown }),
            Cancellation);
        await TaskInAsync(Backend, "API: export");
        var changed = await ManagerCuts.CutRawAsync(Frontend.Release, asShown, Cancellation);
        var linesAfterThree = await ReleaseLinesAsync();
        await CutAsync(Backend.Release);
        var notOpen = await ManagerCuts.CutRawAsync(Frontend.Release, asShown, Cancellation);

        var lines = await ReleaseLinesAsync();
        var records = await CutRecordsAsync();
        var placement = await PlacementAsync(web);
        Assert.Multiple(() =>
        {
            AssertRefusal(taken, HttpStatusCode.Conflict, "release-version-taken", "Mobile", "1.4.0");
            AssertRefusal(empty, HttpStatusCode.UnprocessableEntity, "release-empty", "Backend", "2.5.0");
            AssertRefusal(changed, HttpStatusCode.Conflict, "release-changed", "Backend", "2.5.0");
            Assert.That(linesAfterThree, Is.EqualTo(NothingCut));
            AssertRefusal(notOpen, HttpStatusCode.UnprocessableEntity, "release-not-open", "Backend", "2.5.0");
            Assert.That(
                lines,
                Is.EqualTo(new[]
                {
                    "Backend 2.5.0 CUT", "Backend 2.6.0 OPEN", "Frontend 3.1.0 OPEN", "Main 1.0.0 OPEN", "Mobile 1.4.0 OPEN",
                }));
            Assert.That(records.SelectMany(row => row.TargetIds), Is.EqualTo(new[] { Backend.Release }));
            Assert.That(placement.ReleaseId, Is.EqualTo(Frontend.Release));
        });
    }

    [Test, Category("AC10"), Category("TP-040")]
    public async Task Should_FollowWhatIsChosen_When_TheOtherReleaseIsAddedAndTheNeededIssueHeldBack()
    {
        var web = await TaskInAsync(Frontend, "Web: refund button");
        var api = await TaskInAsync(Backend, "API: refunds");
        await TaskInAsync(Backend, "API: order history");
        await NeedAsync(web, api);
        var seenFrontend = await SeenAsync(Frontend);
        var seenBackend = await SeenAsync(Backend);

        var alone = await ManagerCuts.CutRawAsync(Frontend.Release, JointBodies.Cut(seenFrontend), Cancellation);
        var heldBack = await ManagerCuts.CutRawAsync(
            Frontend.Release,
            JointBodies.Cut(seenFrontend).With("also", new[] { JointBodies.Also(Backend.Release, seenBackend, [api]) }),
            Cancellation);
        var linesAfterRefusals = await ReleaseLinesAsync();
        await ManagerCuts.CutAsync(
            Frontend.Release,
            JointBodies.Cut(seenFrontend).With("also", new[] { JointBodies.Also(Backend.Release, seenBackend) }),
            Cancellation);

        var lines = await ReleaseLinesAsync();
        Assert.Multiple(() =>
        {
            AssertRefusal(alone, HttpStatusCode.Conflict, "release-needs-unmet", web, api);
            AssertRefusal(heldBack, HttpStatusCode.Conflict, "release-needs-unmet", web, api);
            Assert.That(linesAfterRefusals, Is.EqualTo(NothingCut));
            Assert.That(
                lines,
                Is.EqualTo(new[]
                {
                    "Backend 2.5.0 CUT", "Backend 2.6.0 OPEN", "Frontend 3.1.0 CUT", "Frontend 3.2.0 OPEN", "Main 1.0.0 OPEN",
                    "Mobile 1.4.0 OPEN",
                }));
        });
    }

    [Test, Category("AC15"), Category("TP-041")]
    public async Task Should_NameEveryUnmetPairOfEveryRelease_When_AJointCutAcknowledgesNone()
    {
        var web = await TaskInAsync(Frontend, "Web: refund button");
        var api = await TaskInAsync(Backend, "API: refunds");
        var unreleased = await UnreleasedAsync("API: export");
        var app = await TaskInAsync(Mobile, "App: icons");
        await NeedAsync(web, unreleased);
        await NeedAsync(api, app);
        var frontend = await ManagerCuts.PreviewAsync(Frontend.Release, Cancellation);
        var backend = await ManagerCuts.PreviewAsync(Backend.Release, Cancellation);
        var body = JointBodies.Cut(Keys(frontend.Contents))
            .With("also", new[] { JointBodies.Also(Backend.Release, Keys(backend.Contents)) });

        var refused = await ManagerCuts.CutRawAsync(Frontend.Release, body, Cancellation);
        var linesAfterRefusal = await ReleaseLinesAsync();
        await ManagerCuts.CutAsync(
            Frontend.Release,
            body.Copy().With("acknowledgedNeeds", new[] { JointBodies.Pair(web, unreleased), JointBodies.Pair(api, app) }),
            Cancellation);

        var lines = await ReleaseLinesAsync();
        Assert.Multiple(() =>
        {
            Assert.That(Pairs(frontend), Is.EqualTo(new[] { (web, unreleased) }));
            Assert.That(Pairs(backend), Is.EqualTo(new[] { (api, app) }));
            AssertRefusal(refused, HttpStatusCode.Conflict, "release-needs-unmet", web, unreleased, api, app);
            Assert.That(linesAfterRefusal, Is.EqualTo(NothingCut));
            Assert.That(
                lines,
                Is.EqualTo(new[]
                {
                    "Backend 2.5.0 CUT", "Backend 2.6.0 OPEN", "Frontend 3.1.0 CUT", "Frontend 3.2.0 OPEN", "Main 1.0.0 OPEN",
                    "Mobile 1.4.0 OPEN",
                }));
        });
    }
}
