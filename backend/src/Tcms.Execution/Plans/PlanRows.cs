using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;
using TestPlanRow = Tcms.Execution.Persistence.TestPlan;

namespace Tcms.Execution.Plans;

internal static class PlanRows
{
    /// <summary>
    /// The live plan of this project, tracked, archived ones included. The project predicate is the second gate of a two-segment
    /// path: a sibling project's plan passes RLS and the company filter.
    /// </summary>
    public static Task<TestPlanRow?> LivePlanAsync(this TcmsDbContext db, Guid projectId, Guid planId, CancellationToken cancellationToken) =>
        db.Set<TestPlanRow>()
            .SingleOrDefaultAsync(plan => plan.Id == planId && plan.ProjectId == projectId && plan.DeletedAt == null, cancellationToken);
}
