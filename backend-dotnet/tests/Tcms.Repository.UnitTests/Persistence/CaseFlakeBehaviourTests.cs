using Tcms.Repository.Persistence;

namespace Tcms.Repository.UnitTests.Persistence;

/// <summary>The authored half of <c>case_flake</c>: quarantine and release, and the unscored row that carries them for a case never run.</summary>
[TestFixture]
public sealed class CaseFlakeBehaviourTests
{
    private static readonly Guid Case = Guid.Parse("0193f000-0000-7000-8000-00000000f001");
    private static readonly Guid Company = Guid.Parse("0193f000-0000-7000-8000-00000000f002");
    private static readonly Guid Project = Guid.Parse("0193f000-0000-7000-8000-00000000f003");
    private static readonly Guid Lead = Guid.Parse("0193f000-0000-7000-8000-00000000f004");
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 9, 0, 0, TimeSpan.Zero);

    [Test]
    public void Should_BeAnUnscoredRowWithNoEvidenceAndNoQuarantine_When_ACaseHasNeverBeenRun()
    {
        var row = CaseFlake.Unscored(Case, Company, Project, Now);

        Assert.Multiple(() =>
        {
            Assert.That((row.CaseId, row.CompanyId, row.ProjectId), Is.EqualTo((Case, Company, Project)));
            Assert.That(new[] { row.Executions, row.Transitions, row.Alternations, row.Cells }, Is.EqualTo(new[] { 0, 0, 0, 0 }));
            Assert.That(row.FlakeScore, Is.Null);
            Assert.That(row.Quarantined, Is.False);
            Assert.That(row.ComputedAt, Is.EqualTo(Now.UtcDateTime));
        });
    }

    [Test]
    public void Should_RecordTheReasonTheDeciderAndTheTime_When_Quarantined()
    {
        var row = CaseFlake.Unscored(Case, Company, Project, Now);

        row.Quarantine("Fails on Fridays", Lead, Now.AddHours(1));

        Assert.That(
            (row.Quarantined, row.QuarantineReason, row.QuarantinedBy, row.QuarantinedAt),
            Is.EqualTo((true, "Fails on Fridays", (Guid?)Lead, (DateTime?)Now.AddHours(1).UtcDateTime)));
    }

    [Test]
    public void Should_ClearAllFourAuthoredColumns_When_Released()
    {
        var row = CaseFlake.Unscored(Case, Company, Project, Now);
        row.Quarantine("Fails on Fridays", Lead, Now);

        row.Release();

        Assert.That((row.Quarantined, row.QuarantineReason, row.QuarantinedBy, row.QuarantinedAt), Is.EqualTo((false, (string?)null, (Guid?)null, (DateTime?)null)));
    }
}
