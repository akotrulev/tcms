using Tcms.Repository.Persistence;

namespace Tcms.Repository.UnitTests.Persistence;

/// <summary>A proposal is written once and decided once; its verdict source is derived from whether a verdict was claimed, never taken from the caller.</summary>
[TestFixture]
public sealed class AiProposalBehaviourTests
{
    private static readonly Guid Id = Guid.Parse("0193f000-0000-7000-8000-00000000f201");
    private static readonly Guid Company = Guid.Parse("0193f000-0000-7000-8000-00000000f202");
    private static readonly Guid Project = Guid.Parse("0193f000-0000-7000-8000-00000000f203");
    private static readonly Guid Agent = Guid.Parse("0193f000-0000-7000-8000-00000000f204");
    private static readonly Guid Reviewer = Guid.Parse("0193f000-0000-7000-8000-00000000f205");
    private static readonly Guid Case = Guid.Parse("0193f000-0000-7000-8000-00000000f206");
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 9, 0, 0, TimeSpan.Zero);

    private static AiProposal Filed(string? claimedVerdict) =>
        AiProposal.File(Id, Company, Project, null, "{}", "Title", claimedVerdict, null, null, Agent, null, "key", null, null, Now);

    [Test]
    public void Should_BeUnverifiedFromNoSource_When_NoVerdictWasClaimed()
    {
        var row = Filed(null);

        Assert.That((row.Status, row.Verdict, row.VerdictSource), Is.EqualTo(("PENDING", "UNVERIFIED", "NONE")));
    }

    [TestCase("GROUNDED")]
    [TestCase("UNVERIFIED")]
    public void Should_BeExternal_When_AnyVerdictWasClaimed(string claimed)
    {
        var row = Filed(claimed);

        Assert.That((row.Verdict, row.VerdictSource), Is.EqualTo((claimed, "EXTERNAL")));
    }

    [Test]
    public void Should_RecordTheCaseAndTheDecider_When_Accepted()
    {
        var row = Filed(null);

        row.Accept(Case, Reviewer, Now.AddHours(1));

        Assert.That(
            (row.Status, row.AcceptedCaseId, row.DecidedBy, row.DecidedAt),
            Is.EqualTo(("ACCEPTED", (Guid?)Case, (Guid?)Reviewer, (DateTime?)Now.AddHours(1).UtcDateTime)));
    }

    [Test]
    public void Should_RecordTheNoteAndTheDecider_When_Rejected()
    {
        var row = Filed(null);

        row.Reject(Reviewer, "Duplicate", Now.AddHours(1));

        Assert.That((row.Status, row.DecisionNote, row.DecidedBy, row.AcceptedCaseId), Is.EqualTo(("REJECTED", "Duplicate", (Guid?)Reviewer, (Guid?)null)));
    }
}
