using Tcms.Http.Contract;

namespace Tcms.Execution.UnitTests;

[TestFixture]
public sealed class PinnedSnapshotTests
{
    [Test]
    public void Should_ReadEveryMember_When_TheSnapshotIsFull()
    {
        const string Snapshot = """
            {"key":"TC-1","keySeq":1,"title":"Refund","stepFormat":"GHERKIN",
             "preconditions":[{"id":"00000000-0000-0000-0000-000000000001","position":1,"conditionId":"00000000-0000-0000-0000-000000000002",
                               "title":"Signed in","body":["a","b"],"inline":false,"inherited":true,"inheritedFrom":"TS-1"}],
             "postconditions":[],
             "steps":[{"id":"00000000-0000-0000-0000-000000000003","position":4,"keyword":"Given","action":"open","testData":"d",
                       "expectedResult":"e","docString":"doc","dataTable":[["a",null,7],"not a row"]}]}
            """;

        var pinned = PinnedSnapshot.Read(3, Snapshot);

        Assert.Multiple(() =>
        {
            Assert.That(pinned.CaseKey, Is.EqualTo("TC-1"));
            Assert.That(pinned.KeySeq, Is.EqualTo(1));
            Assert.That(pinned.Title, Is.EqualTo("Refund"));
            Assert.That(pinned.VersionNo, Is.EqualTo(3));
            Assert.That(pinned.StepFormat, Is.EqualTo(StepFormat.GHERKIN));
            Assert.That(pinned.Preconditions[0].Title, Is.EqualTo("Signed in"));
            Assert.That(pinned.Preconditions[0].Body, Is.EqualTo(new[] { "a", "b" }));
            Assert.That(pinned.Preconditions[0].Inherited, Is.True);
            Assert.That(pinned.Preconditions[0].Inline, Is.False);
            Assert.That(pinned.Preconditions[0].ConditionId, Is.EqualTo(new Guid("00000000-0000-0000-0000-000000000002")));
            Assert.That(pinned.Postconditions, Is.Empty);
            Assert.That(pinned.Steps[0].Position, Is.EqualTo(4));
            Assert.That(pinned.Steps[0].Keyword, Is.EqualTo("Given"));
            Assert.That(pinned.Steps[0].DocString, Is.EqualTo("doc"));
            Assert.That(pinned.Steps[0].DataTable![0], Is.EqualTo(new[] { "a", string.Empty, "7" }));
            Assert.That(pinned.Steps[0].DataTable![1], Is.Empty);
        });
    }

    [Test]
    public void Should_FillTheGaps_When_AnOlderSnapshotLacksMembers()
    {
        var pinned = PinnedSnapshot.Read(1, """{"steps":[{},{"position":"x","dataTable":[]}]}""");

        Assert.Multiple(() =>
        {
            Assert.That(pinned.CaseKey, Is.Null);
            Assert.That(pinned.KeySeq, Is.Zero);
            Assert.That(pinned.StepFormat, Is.EqualTo(StepFormat.STRUCTURED));
            Assert.That(pinned.Preconditions, Is.Empty);
            Assert.That(pinned.Steps.Select(step => step.Position), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(pinned.Steps[0].Action, Is.Empty);
            Assert.That(pinned.Steps[0].StepId, Is.Null);
            Assert.That(pinned.Steps[1].DataTable, Is.Null);
        });
    }
}
