using Tcms.Execution.Executions;
using Tcms.Execution.UnitTests.Runs;

namespace Tcms.Execution.UnitTests.Executions;

[TestFixture]
public sealed class ResultRulesTests
{
    private static readonly Guid Passed = TestIds.Of(1);
    private static readonly Guid Pinned = TestIds.Of(2);
    private static readonly Guid Unknown = TestIds.Of(3);

    private static IReadOnlyDictionary<string, IReadOnlyList<string>> Errors(ExecutionResultBody body) =>
        ResultRules.Validate(body, new HashSet<Guid> { Passed }, new HashSet<Guid> { Pinned }).ToDictionary();

    [Test]
    public void Should_FindNothing_When_TheVerdictAndItsStepsAreTheProjectsOwn()
    {
        var body = new ExecutionResultBody(
            Passed, "ok", 0, [new StepResultBody(Pinned, Passed, null), new StepResultBody(Pinned, null, "note")]);

        Assert.That(Errors(body), Is.Empty);
    }

    [Test]
    public void Should_AnswerOnTheStatusAlone_When_ItIsMissing()
    {
        var errors = Errors(new ExecutionResultBody(null, null, -1, [null]));

        Assert.That(errors.Keys, Is.EqualTo(new[] { "statusId" }));
    }

    [Test]
    public void Should_GatherEveryFaultInFieldOrder_When_SeveralAreWrong()
    {
        var errors = Errors(new ExecutionResultBody(
            Unknown,
            null,
            -1,
            [null, new StepResultBody(null, null, null), new StepResultBody(Unknown, null, null),
                new StepResultBody(Pinned, Unknown, null)]));

        Assert.Multiple(() =>
        {
            Assert.That(errors.Keys, Is.EqualTo(new[] { "statusId", "stepResults", "durationMs" }));
            Assert.That(errors["stepResults"], Is.EqualTo(new[]
            {
                "A step result is missing its stepId.",
                "A step result is missing its stepId.",
                $"Step {Unknown:D} is not part of the version this run pinned.",
                $"Step {Pinned:D} names a result status this project does not use.",
            }));
            Assert.That(errors["durationMs"], Is.EqualTo(new[] { "A duration cannot be negative." }));
        });
    }

    [TestCase(int.MaxValue, false)]
    [TestCase(int.MaxValue + 1L, true)]
    public void Should_RefuseADurationTheResponseCannotCarry_When_ItPassesTheContractsRange(long duration, bool refused)
    {
        var errors = Errors(new ExecutionResultBody(Passed, null, duration, null));

        Assert.That(errors.ContainsKey("durationMs"), Is.EqualTo(refused));
    }
}
