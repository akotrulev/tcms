using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Tcms.Http;
using Tcms.Http.Contract;
using TestPlanRow = Tcms.Execution.Persistence.TestPlan;

namespace Tcms.Execution.Plans;

/// <summary>
/// A plan's execution-relevant content, the thing a version records — the Java <c>PlanSnapshot</c> and the rendering half of
/// <c>PlanVersions</c>. The hash is SHA-256 over the stored text, which is not promised byte-equal to Jackson's (plan 027 D25).
/// </summary>
internal sealed record PlanSnapshot(
    string? MilestoneName,
    DateOnly? MilestoneDate,
    IReadOnlyList<Criterion> EntryCriteria,
    IReadOnlyList<Criterion> ExitCriteria,
    PlanScope Scope)
{
    public static PlanSnapshot Of(TestPlanRow plan, PlanScope scope) =>
        new(plan.MilestoneName, plan.MilestoneDate, PlanCriteria.Parse(plan.EntryCriteria), PlanCriteria.Parse(plan.ExitCriteria), scope);

    public (string Text, string Hash) Rendered()
    {
        var text = JsonSerializer.Serialize(this, TcmsJson.Options);
        return (text, Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text))));
    }
}
