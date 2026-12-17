using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The case bodies the suite composition tests send (plan 027 Q1): a structured case with one step, and an edit that carries
/// a stored case back so a <c>PATCH</c> changes only what the test names.
/// </summary>
public static class CaseInputs
{
    /// <summary>A structured manual case titled <paramref name="title"/> with one step, filed in <paramref name="suiteId"/> or nowhere.</summary>
    public static TestCaseInput Titled(string title, Guid? suiteId) =>
        new(
            null,
            AutomationStatus.MANUAL,
            null,
            null,
            null,
            null,
            "Seeded by the suite composition tests.",
            120,
            "It works.",
            null,
            "Prove it.",
            null,
            null,
            null,
            Priority.HIGH,
            Priority.HIGH,
            StepFormat.STRUCTURED,
            [new TestStepInput("Do the thing", null, null, null, null, null, null)],
            suiteId,
            null,
            title);

    /// <summary><paramref name="stored"/> as an edit: same title, suite, steps (by id) and tags, ready for one member to change.</summary>
    public static TestCaseInput Edit(TestCase stored)
    {
        ArgumentNullException.ThrowIfNull(stored);
        return Titled(stored.Title, stored.SuiteId) with
        {
            Steps = stored.Steps.Select(step => new TestStepInput(step.Action, null, null, null, step.Id, null, null)).ToList(),
            Tags = stored.Tags,
        };
    }
}
