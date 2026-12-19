using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The bodies the suite write tests send (plan 027 Q1). A member left out of an input is absent on the wire, which the
/// endpoint reads as "leave it alone"; an empty list is "clear it".
/// </summary>
public static class SuiteInputs
{
    /// <summary>A suite called <paramref name="name"/> and nothing else — the rename dialog's whole payload.</summary>
    public static SuiteInput Named(string name) => new(null, null, name, null, null, null);

    /// <summary>A suite called <paramref name="name"/> carrying both condition lists — always both, never one.</summary>
    public static SuiteInput Named(string name, IReadOnlyList<Guid> preconditions, IReadOnlyList<Guid> postconditions) =>
        new(null, null, name, References(postconditions), References(preconditions), null);

    /// <summary>A suite called <paramref name="name"/> that claims <paramref name="caseIds"/> individually.</summary>
    public static SuiteInput Claiming(string name, params Guid[] caseIds) => new(caseIds, null, name, null, null, null);

    /// <summary>A suite called <paramref name="name"/> whose tag rules are <paramref name="tagRules"/>.</summary>
    public static SuiteInput Ruled(string name, params string[] tagRules) => new(null, null, name, null, null, tagRules);

    private static List<CaseConditionInput> References(IReadOnlyList<Guid> conditionIds) =>
        conditionIds.Select(id => new CaseConditionInput(id, null)).ToList();
}
