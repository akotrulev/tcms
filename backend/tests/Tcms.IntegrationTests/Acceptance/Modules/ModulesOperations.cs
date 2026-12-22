using RestSharp;

namespace Tcms.IntegrationTests.Acceptance.Modules;

/// <summary>
/// One literal row per operation tagged <c>time</c>, <c>staffing</c>, <c>clients</c> or <c>billing</c> in
/// <c>openapi.yaml</c>: 12 + 15 + 10 + 19 = 56. <c>GET /clients/{clientId}/billing</c> is tagged <c>clients</c> and
/// served by Billing, so it is refused as Billing (test plan OQ1).
/// </summary>
public static class ModulesOperations
{
    private const string Meeting = """{"subjectType":"MEETING","spentOn":"2026-12-15","hours":1}""";
    private const string Allocation = """{"personId":"{userId}","percent":10,"startsOn":"2026-12-07","endsOn":"2026-12-20"}""";
    private const string Window = "?from=2026-08-03&to=2026-08-16";
    private const string Contact = """{"name":"Sam Ortiz"}""";
    private const string Client = """{"name":"Kite Ltd"}""";
    private const string RateCard =
        """{"clientId":"{clientId}","currency":"EUR","entries":[{"scope":"ALL_ROLES","hourlyRate":100,"effectiveFrom":"2026-01-01"}]}""";

    public static IReadOnlyList<ModulesOperation> All { get; } =
    [
        Time(Method.Get, "/timesheets/periods/current"),
        Time(Method.Get, "/timesheets/periods"),
        Time(Method.Get, "/timesheets/periods/{periodId}"),
        Time(Method.Post, "/timesheets/entries", json: Meeting),
        Time(Method.Patch, "/timesheets/entries/{entryId}", json: Meeting),
        Time(Method.Delete, "/timesheets/entries/{entryId}"),
        Time(Method.Post, "/timesheets/periods/{periodId}/submit"),
        Time(Method.Get, "/timesheets/approvals"),
        Time(Method.Post, "/timesheets/periods/{periodId}/decision", json: """{"decision":"REJECT","note":"Split it"}"""),
        Time(Method.Get, "/time/rollup/issues/{key}", "/time/rollup/issues/{issueKey}"),
        Time(Method.Get, "/time/rollup/issues", "/time/rollup/issues?key={issueKey}"),
        Time(Method.Get, "/time/rollup/epics/{key}", "/time/rollup/epics/{epicKey}"),

        Staffing(Method.Get, "/staffing/people"),
        Staffing(Method.Get, "/staffing/people/{userId}"),
        Staffing(Method.Put, "/staffing/people/{userId}/profile", json: """{"weeklyHours":32}"""),
        Staffing(Method.Put, "/staffing/people/{userId}/skills", json: """{"skillIds":[]}"""),
        Staffing(Method.Get, "/staffing/people/{userId}/absences"),
        Staffing(Method.Post, "/staffing/people/{userId}/absences", json: """{"startsOn":"2026-12-21","endsOn":"2026-12-22","kind":"LEAVE"}"""),
        Staffing(Method.Delete, "/staffing/people/{userId}/absences/{absenceId}"),
        Staffing(Method.Get, "/staffing/skills"),
        Staffing(Method.Post, "/staffing/skills", json: """{"name":"Security"}"""),
        Staffing(Method.Get, "/staffing/capacity", "/staffing/capacity" + Window),
        Staffing(Method.Get, "/staffing/capacity/me", "/staffing/capacity/me" + Window),
        Staffing(Method.Get, "/projects/{projectId}/staffing"),
        Staffing(Method.Post, "/projects/{projectId}/allocations", json: Allocation),
        Staffing(Method.Patch, "/projects/{projectId}/allocations/{allocationId}", json: """{"percent":20}"""),
        Staffing(Method.Delete, "/projects/{projectId}/allocations/{allocationId}"),

        Clients(Method.Get, "/clients"),
        Clients(Method.Post, "/clients", Client),
        Clients(Method.Get, "/clients/{clientId}"),
        Clients(Method.Put, "/clients/{clientId}", Client),
        Clients(Method.Delete, "/clients/{clientId}"),
        Clients(Method.Post, "/clients/{clientId}/contacts", Contact),
        Clients(Method.Put, "/clients/{clientId}/contacts/{contactId}", Contact),
        Clients(Method.Delete, "/clients/{clientId}/contacts/{contactId}"),
        Clients(Method.Put, "/projects/{projectId}/client", """{"clientId":null}"""),
        Clients(Method.Get, "/projects/{projectId}/settings/client-options"),

        Billing(Method.Get, "/billing/summary"),
        Billing(Method.Get, "/rate-cards"),
        Billing(Method.Post, "/rate-cards", RateCard),
        Billing(Method.Get, "/rate-cards/{rateCardId}"),
        Billing(Method.Put, "/rate-cards/{rateCardId}", RateCard),
        Billing(Method.Delete, "/rate-cards/{rateCardId}"),
        Billing(Method.Get, "/budgets"),
        Billing(Method.Put, "/projects/{projectId}/budget", """{"basis":"HOURS","amount":100}"""),
        Billing(Method.Delete, "/projects/{projectId}/budget"),
        Billing(Method.Get, "/projects/{projectId}/budget-burn"),
        Billing(Method.Get, "/invoices"),
        Billing(Method.Post, "/invoices", """{"clientId":"{clientId}","periodStart":"2026-08-01","periodEnd":"2026-08-31"}"""),
        Billing(Method.Get, "/invoices/{invoiceId}"),
        Billing(Method.Delete, "/invoices/{invoiceId}"),
        Billing(Method.Post, "/invoices/{invoiceId}/issue"),
        Billing(Method.Get, "/expenses", target: "/expenses?projectId={projectId}"),
        Billing(Method.Post, "/expenses", """{"projectId":"{projectId}","incurredOn":"2026-08-05","description":"A laptop","amount":900,"currency":"EUR"}"""),
        Billing(Method.Delete, "/expenses/{expenseId}"),
        Billing(Method.Get, "/clients/{clientId}/billing"),
    ];

    private static ModulesOperation Time(Method method, string path, string? target = null, string? json = null) =>
        new(method, path, ModulesExpected.Time) { Target = target, Json = json };

    private static ModulesOperation Staffing(Method method, string path, string? target = null, string? json = null) =>
        new(method, path, ModulesExpected.Staffing) { Target = target, Json = json };

    private static ModulesOperation Clients(Method method, string path, string? json = null) =>
        new(method, path, ModulesExpected.Clients) { Json = json };

    private static ModulesOperation Billing(Method method, string path, string? json = null, string? target = null) =>
        new(method, path, ModulesExpected.Billing) { Target = target, Json = json };
}
