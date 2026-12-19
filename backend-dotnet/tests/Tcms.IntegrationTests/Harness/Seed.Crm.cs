namespace Tcms.IntegrationTests.Harness;

/// <summary>A client and its attachment to a project, written past the endpoints (plan 032 Q1).</summary>
public sealed partial class Seed
{
    /// <summary>A client of <paramref name="companyId"/> called <paramref name="name"/>, <c>ACTIVE</c> or <c>ARCHIVED</c>.</summary>
    public async Task<Guid> ClientAsync(Guid companyId, string name, string status, CancellationToken cancellationToken)
    {
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            "INSERT INTO client (id, company_id, name, status) VALUES (@id, @company, @name, @status)",
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("name", name),
            ("status", status));
        return id;
    }

    public Task AttachClientAsync(Guid companyId, Guid projectId, Guid clientId, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE project SET client_id = @client WHERE id = @project",
            cancellationToken,
            ("client", clientId),
            ("project", projectId));
}
