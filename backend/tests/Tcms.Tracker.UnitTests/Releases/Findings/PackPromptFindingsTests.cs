using Tcms.Http.Contract;
using Tcms.Tracker.Releases.Packs;
using Tcms.Tracker.UnitTests.Releases.Packs;

namespace Tcms.Tracker.UnitTests.Releases.Findings;

/// <summary>
/// The findings of the prompt's report part (spec <c>docs/specs/2026-12-20-findings-design.md</c>, "The prompt"; AC14): what is
/// read before recording, what is recorded, what is never done, and that no procedure of a stack's own takes any of it out.
/// </summary>
[TestFixture]
public sealed class PackPromptFindingsTests
{
    private const string ReleaseId = "01900000-0000-7000-8000-0000000000c1";
    private const string ProjectId = "01900000-0000-7000-8000-0000000000d1";
    private const string OwnProcedure = "1. Only smoke test.";
    private const string ReleasePage = "https://tcms.example.test/projects/" + ProjectId + "/releases/" + ReleaseId;

    private const string ReadsAndNotes =
        "2. Before recording a finding, read what is there with `tcms_read_findings` (`view` `list`): {0}. "
        + "The same thing already there gets a note that says \"seen again\" (`tcms_write_finding`, `action` `note`, "
        + "`release` `" + ReleaseId + "`, `findingId`, `body`, `runId`), not a second finding.\n";

    private static ReleasePack Pack() =>
        new(PackViews.Payments, "Payments", false, [], null, null, 1, 1, new Guid(ReleaseId), "Backend", AreaTestState.TO_DO, "2.4.0");

    private static string ReportOf(ReleasePack pack, string? procedure = null)
    {
        var prompt = PackPromptBuilder.Build(new PackPromptData(
            new Uri("https://tcms.example.test/"), new Guid(ProjectId), "Parcel", procedure, pack, new RunbookSoFar(0, null)));
        var from = prompt.IndexOf("## Report\n", StringComparison.Ordinal);
        return prompt[from..prompt.IndexOf("## Fixed rules\n", StringComparison.Ordinal)];
    }

    [Test]
    public void Should_HaveTheReleasesAndTheAreasClosedFindingsReadFirst_When_ThePartHasAnArea() =>
        Assert.That(
            ReportOf(Pack()),
            Does.Contain(string.Format(
                System.Globalization.CultureInfo.InvariantCulture,
                ReadsAndNotes,
                $"this release's (`release` `{ReleaseId}`) and the area's closed ones (`areaId` `{PackViews.Payments:D}`, `status` `CLOSED`)")));

    [Test]
    public void Should_HaveTheClosedFindingsReadAmongTheReleases_When_ThePartHasNoArea()
    {
        var report = ReportOf(Pack() with { AreaId = null, AreaName = null });

        Assert.Multiple(() =>
        {
            Assert.That(
                report,
                Does.Contain(string.Format(
                    System.Globalization.CultureInfo.InvariantCulture,
                    ReadsAndNotes,
                    $"this release's (`release` `{ReleaseId}`), the closed ones included")));
            Assert.That(report, Does.Not.Contain("`areaId`"));
        });
    }

    [TestCase(null)]
    [TestCase(OwnProcedure)]
    public void Should_HaveCompleteFindingsRecordedAndNothingDecided_When_AnyProcedureIsUsed(string? procedure)
    {
        var report = ReportOf(Pack(), procedure);

        Assert.That(
            report,
            Does.Contain(
                "4. Record one finding for each failed test, each known problem that showed and each thing that works wrong, "
                + $"with `tcms_write_finding` (`action` `create`, `release` `{ReleaseId}`, `runId`). "
                + "Make each report complete: the steps, what was expected and what decides it, what happened, the account, and "
                + "evidence or why there is none. "
                + "Where nothing written decides what was expected, record a question (`kind` `QUESTION`).\n"
                + "5. Never verify, log, rule or close a finding: a person does that.\n"));
        Assert.That(
            report,
            Does.Contain(
                $"7. Tell the tester what was recorded, what waits and the release page for this part: {ReleasePage}. "
                + $"Say how many findings there are and where they are: {ReleasePage}/findings\n"));
    }

    [Test]
    public void Should_NoLongerHaveBugsDrafted_When_TheDefaultProcedureIsUsed() =>
        Assert.Multiple(() =>
        {
            Assert.That(PackPromptBuilder.DefaultProcedure, Does.Not.Contain("Draft bugs"));
            Assert.That(PackPromptBuilder.DefaultProcedure, Does.EndWith("deviations, what stays changed."));
        });
}
