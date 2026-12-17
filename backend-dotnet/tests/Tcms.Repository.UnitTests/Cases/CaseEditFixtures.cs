using Tcms.Http.Contract;
using Tcms.Repository.Cases;
using Tcms.Repository.Suites;

namespace Tcms.Repository.UnitTests.Cases;

/// <summary>
/// A valid <see cref="CaseRequest"/> and a neutral <see cref="CaseEditContext"/>, each changed one member at a time with <c>with</c>, so a test
/// is about the rule it names and never fails for a missing title. A payload that failed for another reason would pass every arm for the wrong one.
/// </summary>
internal static class CaseEditFixtures
{
    public static readonly Guid Suite = Guid.Parse("0193f000-0000-7000-8000-00000000ce01");
    public static readonly Guid StepOne = Guid.Parse("0193f000-0000-7000-8000-00000000ce02");

    public static CaseRequest Request(StepFormat format = StepFormat.STRUCTURED, params StepRequest?[] steps) =>
        new(
            "Refund the whole captured amount",
            Suite,
            null,
            null,
            null,
            format,
            Priority.HIGH,
            null,
            AutomationStatus.MANUAL,
            null,
            null,
            null,
            steps,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null);

    public static StepRequest Step(string? keyword, string? action, Guid? id = null) =>
        new(id, keyword, action, null, null, null, null);

    public static CaseEditContext Context(CaseEdit.ProcedureRule procedure = CaseEdit.ProcedureRule.Deferred) =>
        new(
            new HashSet<Guid> { Suite },
            new HashSet<Guid> { StepOne },
            ClassificationVocabulary.None,
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            [],
            [],
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            [],
            new HashSet<string>(),
            null,
            [],
            procedure);

    public static IReadOnlyDictionary<string, IReadOnlyList<string>> ErrorsOf(CaseRequest request, CaseEditContext? context = null) =>
        CaseEdit.Validate(request, context ?? Context()) is CaseEdit.Outcome.Invalid invalid
            ? invalid.Errors
            : new Dictionary<string, IReadOnlyList<string>>();

    public static CaseEdit.Outcome.Valid ValidOf(CaseRequest request, CaseEditContext? context = null) =>
        CaseEdit.Validate(request, context ?? Context()) as CaseEdit.Outcome.Valid
        ?? throw new InvalidOperationException("The payload was expected to validate.");

    public static ConditionRefBody Condition(Guid id) => new(id, null);
}
