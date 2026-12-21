namespace Tcms.IntegrationTests.Harness;

/// <summary>Rows plan 038's acceptance tests set past the API: a stack or a project archived while its issues still hold it, and a release's status.</summary>
public sealed partial class Seed
{
    /// <summary>The stack's <c>archived_at</c> set, as archiving it leaves the row; issues that name it keep naming it.</summary>
    public Task StackArchivedRowAsync(Guid companyId, Guid stackId, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE stack SET archived_at = now() WHERE id = @stack",
            cancellationToken,
            ("stack", stackId));

    /// <summary>The project's <c>archived_at</c> set.</summary>
    public Task ProjectArchivedRowAsync(Guid companyId, Guid projectId, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE project SET archived_at = now() WHERE id = @project",
            cancellationToken,
            ("project", projectId));
}
