namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The rows the dashboard tests write past the API (plan 027 Q7): a case's creation day, which the API stamps with the present, and the
/// <c>case_health</c> row a recompute would have written — so the segmentation is asserted without standing the recompute up (Java's
/// <c>recordLastResult</c>: <c>repository</c> may not import <c>execution</c>, the derivation is the case-health tests').
/// </summary>
public sealed partial class Seed
{
    /// <summary><paramref name="caseId"/> created, and last written, at <paramref name="at"/>.</summary>
    public Task CaseCreatedAtAsync(Guid companyId, Guid caseId, DateTimeOffset at, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE test_case SET created_at = @at, updated_at = @at WHERE id = @case",
            cancellationToken,
            ("at", at),
            ("case", caseId));

    /// <summary>A health row for <paramref name="caseId"/> whose last result was of <paramref name="kind"/> in Chrome, as of now.</summary>
    public Task CaseHealthResultAsync(Guid companyId, Guid projectId, Guid caseId, string kind, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            """
            INSERT INTO case_health (case_id, company_id, project_id, last_status_kind, last_executed_at, last_configuration_name)
            VALUES (@case, @company, @project, @kind, now(), 'Chrome')
            ON CONFLICT (case_id) DO UPDATE
               SET last_status_kind = EXCLUDED.last_status_kind,
                   last_executed_at = EXCLUDED.last_executed_at,
                   last_configuration_name = EXCLUDED.last_configuration_name
            """,
            cancellationToken,
            ("case", caseId),
            ("company", companyId),
            ("project", projectId),
            ("kind", kind));
}
