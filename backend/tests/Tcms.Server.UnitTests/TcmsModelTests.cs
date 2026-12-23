using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy.Persistence;

namespace Tcms.Server.UnitTests;

/// <summary>
/// The composition root registers every module's mappings with the one <see cref="TcmsDbContext"/>
/// (plan 025 D6): the model the host builds holds every module's tables, filtered by company exactly
/// where the table is under row-level security (plan 026 D10). Builds the model only; nothing connects.
/// </summary>
[TestFixture]
public sealed class TcmsModelTests
{
    private const string NeverOpened = "--ConnectionStrings:App=Host=never.invalid;Database=tcms;Username=tcms_app";

    [Test]
    public async Task Should_MapEveryModulesTables_When_TheHostBuildsTheModel()
    {
        await using var app = await TcmsApp.BuildAsync([NeverOpened], CancellationToken.None);
        await using var scope = app.Services.CreateAsyncScope();

        var tables = scope.ServiceProvider.GetRequiredService<TcmsDbContext>().Model.GetEntityTypes()
            .Select(entity => entity.GetTableName());

        Assert.That(tables, Is.EquivalentTo(new[]
        {
            "company", "audit_event", "instance_audit_event", "outbox", "attachment",
            "app_user", "user_identity", "user_social_identity", "company_membership", "company_email_domain",
            "membership_invitation", "identity_provider", "role", "permission", "role_assignment",
            "instance_role_assignment", "team", "team_membership", "api_token", "api_token_lookup",
            "project", "project_settings", "project_repository", "case_status", "classification_dimension",
            "classification_value", "review", "review_assignment", "review_comment", "review_participation",
            "sso_login_attempt", "social_login_attempt",
            "ai_proposal", "case_automation_tag", "case_classification", "case_condition", "case_condition_optout",
            "case_doc_link", "case_flake", "case_health", "case_tag", "condition", "suite", "suite_case",
            "suite_condition", "suite_tag_rule", "suite_version", "test_case", "test_case_draft", "test_case_version",
            "test_step",
            "automation_key_mapping", "configuration", "defect_link", "evidence", "ingestion_job", "plan_scope_item",
            "run_schedule", "step_result", "test_execution", "test_plan", "test_plan_version", "test_run",
            "artifact", "doc_block", "doc_link", "doc_page", "doc_page_version", "doc_space",
            "notification_channel", "notification_delivery", "notification_subscription", "tracker_binding",
            "tracker_identity", "tracker_issue_creation",
            "board", "board_column", "board_column_status", "import_dropped_field", "import_run", "issue", "issue_case_suggestion", "issue_comment",
            "issue_dependency", "issue_doc_link", "issue_label", "issue_label_assignment", "issue_link", "issue_status", "issue_transition",
            "issue_type", "issue_watcher", "refinement_item", "refinement_proposal", "release", "release_area", "release_check", "release_pack_entry", "stack", "issue_fact", "derived_item_annotation", "project_digest",
            "report_artifact", "report_definition", "report_job",
            "client", "client_contact", "timesheet_period", "time_entry", "issue_time_rollup", "person_profile", "skill",
            "person_skill", "allocation", "absence", "rate_card", "rate_card_entry", "budget", "expense", "invoice",
            "invoice_line", "invoice_line_entry", "upload_link", "upload_link_lookup",
            "github_connection", "github_hook_lookup", "issue_pull_request",
            "server_agent", "ai_job", "ai_job_lease",
            "runbook", "runbook_test", "runbook_revision", "runbook_run", "runbook_run_result", "runbook_run_issue", "runbook_run_assumption",
            "release_finding", "release_finding_note",
        }));
    }

    [Test]
    public async Task Should_FilterByCompanyExactlyTheCompanyOwnedTables_When_TheHostBuildsTheModel()
    {
        await using var app = await TcmsApp.BuildAsync([NeverOpened], CancellationToken.None);
        await using var scope = app.Services.CreateAsyncScope();

        var filtered = scope.ServiceProvider.GetRequiredService<TcmsDbContext>().Model.GetEntityTypes()
            .Where(entity => entity.GetDeclaredQueryFilters().Any(filter => filter.Key == TcmsDbContext.CompanyFilterName))
            .Select(entity => entity.GetTableName());

        Assert.That(filtered, Is.EquivalentTo(new[]
        {
            "audit_event", "outbox", "attachment",
            "user_identity", "company_membership", "company_email_domain", "identity_provider", "role_assignment",
            "team", "team_membership", "api_token",
            "project", "project_settings", "project_repository", "case_status", "classification_dimension",
            "classification_value", "review", "review_assignment", "review_comment", "review_participation",
            "ai_proposal", "case_automation_tag", "case_classification", "case_condition", "case_condition_optout",
            "case_doc_link", "case_flake", "case_health", "case_tag", "condition", "suite", "suite_case",
            "suite_condition", "suite_tag_rule", "suite_version", "test_case", "test_case_draft", "test_case_version",
            "test_step",
            "automation_key_mapping", "configuration", "defect_link", "evidence", "ingestion_job", "plan_scope_item",
            "run_schedule", "step_result", "test_execution", "test_plan", "test_plan_version", "test_run",
            "artifact", "doc_block", "doc_link", "doc_page", "doc_page_version", "doc_space",
            "notification_channel", "notification_delivery", "notification_subscription", "tracker_binding",
            "tracker_identity", "tracker_issue_creation",
            "board", "board_column", "board_column_status", "import_dropped_field", "import_run", "issue", "issue_case_suggestion", "issue_comment",
            "issue_dependency", "issue_doc_link", "issue_label", "issue_label_assignment", "issue_link", "issue_status", "issue_transition",
            "issue_type", "issue_watcher", "refinement_item", "refinement_proposal", "release", "release_area", "release_check", "release_pack_entry", "stack", "issue_fact", "derived_item_annotation", "project_digest",
            "report_artifact", "report_definition", "report_job",
            "client", "client_contact", "timesheet_period", "time_entry", "issue_time_rollup", "person_profile", "skill",
            "person_skill", "allocation", "absence", "rate_card", "rate_card_entry", "budget", "expense", "invoice",
            "invoice_line", "invoice_line_entry", "upload_link",
            "github_connection", "issue_pull_request",
            "server_agent", "ai_job",
            "runbook", "runbook_test", "runbook_revision", "runbook_run", "runbook_run_result", "runbook_run_issue", "runbook_run_assumption",
            "release_finding", "release_finding_note",
        }));
    }
}
