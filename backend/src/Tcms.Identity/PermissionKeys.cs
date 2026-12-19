namespace Tcms.Identity;

/// <summary>
/// Every permission key the instance knows, by area — the C# copy of the catalogue. The other two are the
/// <c>permission</c> reference data (<c>V1__initial_schema.sql</c> and the migrations after it) and
/// <c>frontend/src/lib/permissions.ts</c>; <c>Tcms.Identity.UnitTests</c> compares this list with the second, and
/// <c>PermissionEvaluatorTests</c> with the first (an Instance Admin holds exactly the catalogue).
/// </summary>
/// <remarks>
/// A list compiled in, not read from the table as the Java <c>PermissionCatalogue</c> did (plan 026 D22): a new
/// permission arrives as a migration and a release either way, and a key held in the table but missing here fails
/// every evaluation that meets it, loudly, rather than reading as a denial. There is no <c>*</c>: "holds every
/// permission" is derived by comparing with this list.
/// </remarks>
public static class PermissionKeys
{
    public static IReadOnlyList<string> All { get; } =
    [
        // repository
        "suite:manage",
        "suite:delete",
        "case:read",
        "case:create",
        "case:edit",
        "case:delete",
        "library:manage",

        // review
        "case:comment",
        "case:review",
        "suite:review",
        "plan:review",
        "doc:review",
        "case:approve",
        "suite:approve",
        "plan:approve",

        // execution
        "plan:create",
        "plan:edit",
        "plan:delete",
        "run:create",
        "run:execute",
        "run:close",
        "result:submit",
        "result:amend",
        "evidence:attach",
        "evidence:delete",

        // work
        "defect:create",
        "workitem:manage",

        // tracker
        "issue:read",
        "issue:create",
        "issue:edit",
        "issue:delete",
        "issue:comment",
        "issue:workflow",
        "issue:import",

        // board
        "board:read",
        "board:rank",
        "board:configure",

        // releases
        "release:read",
        "release:manage",
        "release:publish",

        // time
        "time:log",
        "time:read",
        "time:edit",
        "time:approve",

        // staffing
        "staffing:read",
        "staffing:allocate",
        "staffing:directory",
        "staffing:profile",
        "staffing:absence",

        // reporting
        "report:view",
        "report:export",

        // documentation
        "doc:read",
        "doc:edit",
        "doc:publish",

        // artifacts
        "artifact:read",
        "artifact:edit",
        "artifact:delete",

        // project
        "project:read",
        "project:audit",
        "project:settings",
        "project:members",
        "integration:manage",

        // clients
        "client:read",
        "client:create",
        "client:edit",
        "client:delete",

        // money
        "ratecard:read",
        "ratecard:manage",
        "billing:read",
        "billing:budget",
        "billing:expense",
        "billing:invoice",
        "billing:issue",

        // company
        "company:read",
        "company:settings",
        "company:members",
        "company:teams",
        "company:vocabulary",
        "company:idp",
        "project:create",
        "token:issue",
        "audit:view",

        // system
        "company:create",
        "company:delete",
        "company:suspend",
        "user:manage",
        "role:manage",
        "system:settings",
        "instance:audit",
    ];
}
