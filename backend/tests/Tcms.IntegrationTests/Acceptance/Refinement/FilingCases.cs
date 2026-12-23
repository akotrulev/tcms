using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Refinement;

/// <summary>TD2's tables as test cases: W-4 by stack set, the text limits of TC-RFN-079 and the outsiders of W-13.</summary>
public static class FilingCases
{
    public static readonly TestCaseData[] ChildTypeColumns =
    [
        Column(
            "K1", "PAY-2", "TP-005",
            [
                "P01: added", "P02: added", "P03: STACK_UNKNOWN", "P03 Ghost: STACK_UNKNOWN", "P04 Task: TYPE_NOT_ALLOWED",
                "P04 Story: TYPE_NOT_ALLOWED", "P04 Epic: TYPE_NOT_ALLOWED", "P04 Chore: TYPE_NOT_ALLOWED",
            ],
            ["P01: Backend", "P02: Backend"]),
        Column(
            "K2", "PAY-1", "TP-006",
            [
                "P05: added", "P06: STACK_NOT_ALLOWED", "P07: STACK_REQUIRED", "P08: added", "P09: STACK_REQUIRED", "P10: added",
                "P11 Sub-task: TYPE_NOT_ALLOWED", "P11 Epic: TYPE_NOT_ALLOWED",
            ],
            ["P05: no stack", "P08: Backend", "P10: Backend"]),
        Column(
            "K1", "PAY-1", "TP-006",
            [
                "P05: added", "P06: STACK_NOT_ALLOWED", "P07: added", "P08: added", "P09: added", "P10: added",
                "P11 Sub-task: TYPE_NOT_ALLOWED", "P11 Epic: TYPE_NOT_ALLOWED",
            ],
            ["P05: no stack", "P07: Backend", "P08: Backend", "P09: Backend", "P10: Backend"]),
        Column(
            "K2", "PAY-2", "TP-007",
            [
                "P01: STACK_REQUIRED", "P02: added", "P03: STACK_UNKNOWN", "P03 Ghost: STACK_UNKNOWN", "P04 Task: TYPE_NOT_ALLOWED",
                "P04 Story: TYPE_NOT_ALLOWED", "P04 Epic: TYPE_NOT_ALLOWED", "P04 Chore: TYPE_NOT_ALLOWED",
            ],
            ["P02: Backend"]),
        Column(
            "K0", "PAY-2", "TP-008",
            [
                "P01: added", "P02: STACK_UNKNOWN", "P03: STACK_UNKNOWN", "P03 Ghost: STACK_UNKNOWN", "P04 Task: TYPE_NOT_ALLOWED",
                "P04 Story: TYPE_NOT_ALLOWED", "P04 Epic: TYPE_NOT_ALLOWED", "P04 Chore: TYPE_NOT_ALLOWED",
            ],
            ["P01: no stack"]),
        Column(
            "K0", "PAY-1", "TP-008",
            [
                "P05: added", "P06: STACK_UNKNOWN", "P07: added", "P08: STACK_UNKNOWN", "P09: added", "P10: STACK_UNKNOWN",
                "P11 Sub-task: TYPE_NOT_ALLOWED", "P11 Epic: TYPE_NOT_ALLOWED",
            ],
            ["P05: no stack", "P07: no stack", "P09: no stack"]),
    ];

    public static readonly TestCaseData[] TextLimits =
    [
        Limit(
            "summary 1000",
            FilingBodies.Of(summary: FilingBodies.Text(1000), criteria: ["One"]),
            FilingBodies.Of(summary: FilingBodies.Text(1001), criteria: ["One"]),
            "summary"),
        Limit(
            "criterion 500",
            FilingBodies.Criteria(FilingBodies.Text(500)),
            FilingBodies.Criteria(FilingBodies.Text(501)),
            "criteria"),
        Limit(
            "title 500",
            FilingBodies.Of(issues: [FilingBodies.Issue("Sub-task", FilingBodies.Text(500), stack: "Backend")]),
            FilingBodies.Of(issues: [FilingBodies.Issue("Sub-task", FilingBodies.Text(501), stack: "Backend")]),
            "issues[0].title"),
        Limit(
            "description 4000",
            FilingBodies.Of(
                issues: [FilingBodies.Issue("Sub-task", "Long", stack: "Backend", description: FilingBodies.Text(4000))]),
            FilingBodies.Of(
                issues: [FilingBodies.Issue("Sub-task", "Long", stack: "Backend", description: FilingBodies.Text(4001))]),
            "issues[0].description"),
        Limit(
            "issue criterion 500",
            FilingBodies.Of(
                issues: [FilingBodies.Issue("Sub-task", "Long", stack: "Backend", criteria: [FilingBodies.Text(500)])]),
            FilingBodies.Of(
                issues: [FilingBodies.Issue("Sub-task", "Long", stack: "Backend", criteria: [FilingBodies.Text(501)])]),
            "issues[0].criteria"),
        Limit(
            "8 criteria on an issue",
            FilingBodies.Of(
                issues: [FilingBodies.Issue("Sub-task", "Wide", stack: "Backend", criteria: FilingBodies.Numbered("Check", 8))]),
            FilingBodies.Of(
                issues: [FilingBodies.Issue("Sub-task", "Wide", stack: "Backend", criteria: FilingBodies.Numbered("Check", 9))]),
            "issues[0].criteria"),
    ];

    public static readonly TestCaseData[] OutsiderCells =
    [
        .. from actor in new[] { "Zed", "Pia", "PiaAssistant", "Uma" }
           from operation in new[] { "read", "material", "file", "reject" }
           select new TestCaseData(actor, operation).SetArgDisplayNames(actor, operation),
    ];

    private static TestCaseData Column(string stacks, string refined, string scenario, string[] outcomes, string[] stored)
    {
        var data = new TestCaseData(stacks, refined, outcomes, stored).SetArgDisplayNames(stacks, refined);
        data.Properties.Add("Category", scenario);
        return data;
    }

    private static TestCaseData Limit(string name, CaseBody atLimit, CaseBody overLimit, string field) =>
        new TestCaseData(atLimit, overLimit, field).SetArgDisplayNames(name);
}
