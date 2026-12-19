using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Tracker;

/// <summary>
/// A run stranded by a restart becomes <c>FAILED</c> with a sentence; a run inside the timeout is left alone. Ports the Java
/// <c>tracker.imports.ImportReaperTest</c> (plan 030 Q3). The sweep's per-company half is driven as the job drives it: in the
/// company's scope, with no transaction around it.
/// </summary>
[TestFixture]
[Category("DotnetOnly")]
public sealed class ImportReaperTests : ImportFixture
{
    private const string Abandoned =
        "The server restarted or lost its connection to the source while this import was running. "
        + "Nothing was written — the project is unchanged.";

    private ImportWorld lead = null!;

    [SetUp]
    public async Task SeedTheProject() =>
        lead = await SeedImportProjectAsync("IMRE", "Import Reaper", "Leonora Lead", RoleIds.TestLead);

    private Task<Guid> StrandedAsync(TimeSpan ago) =>
        Seed.RunningImportAsync(lead.CompanyId, lead.ProjectId, lead.UserId, Host.Time.GetUtcNow() - ago, Cancellation);

    private Task<int> ReapAsync() => new ImportReapFlow(Host).ReapAsync(lead.CompanyId, Cancellation);

    [Test]
    public async Task Should_FailTheRunSayingNothingWasWritten_When_ItIsOlderThanTheTimeout()
    {
        var run = await StrandedAsync(TimeSpan.FromMinutes(90));

        var reaped = await ReapAsync();

        var status = await Rows.RunStatusAsync(lead.CompanyId, run, Cancellation);
        var reason = await Rows.RunFailureReasonAsync(lead.CompanyId, run, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(reaped, Is.EqualTo(1));
            Assert.That(status, Is.EqualTo("FAILED"));
            Assert.That(reason, Is.EqualTo(Abandoned));
        });
    }

    [Test]
    public async Task Should_LeaveTheRunAlone_When_ItIsInsideTheTimeout()
    {
        var run = await StrandedAsync(TimeSpan.FromMinutes(1));

        var reaped = await ReapAsync();

        var status = await Rows.RunStatusAsync(lead.CompanyId, run, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(reaped, Is.Zero, "a run reading a large source is slow, not stranded");
            Assert.That(status, Is.EqualTo("RUNNING"));
        });
    }
}
