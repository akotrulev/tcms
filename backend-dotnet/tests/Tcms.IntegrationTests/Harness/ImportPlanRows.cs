using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness;

/// <summary>The scenario rows of a feature import plan, read by the automation key the Java tests named them with (plan 027 Q5).</summary>
public static class ImportPlanRows
{
    public static IReadOnlyList<ImportRowAction> Actions(FeatureImportPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        return plan.Scenarios.Select(row => row.Action).ToList();
    }

    public static IReadOnlyList<string?> Keys(FeatureImportPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        return plan.Scenarios.Select(row => row.AutomationKey).ToList();
    }

    /// <summary>The row whose <c>automationKey</c> is <paramref name="automationKey"/>; the plan holds exactly one.</summary>
    public static ImportRow For(FeatureImportPlan plan, string automationKey)
    {
        ArgumentNullException.ThrowIfNull(plan);
        var rows = plan.Scenarios.Where(row => row.AutomationKey == automationKey).ToList();
        return rows.Count == 1
            ? rows[0]
            : throw new AssertionException($"expected one row for {automationKey}, the plan has {rows.Count}: {string.Join(", ", Keys(plan))}");
    }
}
