using System.Net;

namespace Tcms.IntegrationTests.Acceptance.Needs;

/// <summary>Which releases one joint cut may name (plan 042 §2), written by G1 for the row no Q class held.</summary>
public sealed class JointCutScopeTests : JointTest
{
    [Test, Category("AC9"), Category("TP-039")]
    public async Task Should_CutNothing_When_AlsoNamesOneReleaseTwiceOrOneOfAnotherProjectOrCompany()
    {
        await TaskInAsync(Frontend, "Web: refund button");
        var seen = await SeenAsync(Frontend);
        var itself = JointBodies.Cut(seen).With("also", new[] { JointBodies.Also(Frontend.Release, seen) });
        var otherProject = JointBodies.Cut(seen).With("also", new[] { JointBodies.Also(World.OtherMainRelease, []) });
        var otherCompany = JointBodies.Cut(seen).With("also", new[] { JointBodies.Also(World.UmbraMainRelease, []) });

        var twice = await ManagerCuts.CutRawAsync(Frontend.Release, itself, Cancellation);
        var ofAnotherProject = await ManagerCuts.CutRawAsync(Frontend.Release, otherProject, Cancellation);
        var ofAnotherCompany = await ManagerCuts.CutRawAsync(Frontend.Release, otherCompany, Cancellation);

        var lines = await ReleaseLinesAsync();
        var records = await CutRecordsAsync();
        Assert.Multiple(() =>
        {
            Assert.That(twice.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), twice.Content);
            Assert.That(ofAnotherProject.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), ofAnotherProject.Content);
            Assert.That(ofAnotherCompany.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), ofAnotherCompany.Content);
            Assert.That(lines, Is.EqualTo(NothingCut));
            Assert.That(records, Is.Empty);
        });
    }
}
