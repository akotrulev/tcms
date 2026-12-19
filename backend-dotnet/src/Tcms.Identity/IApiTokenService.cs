namespace Tcms.Identity;

/// <summary>Issuing an API token. Public so the host's <c>seed-demo-data</c> writes through it (plan 033 D14).</summary>
public interface IApiTokenService
{
    Task<ApiTokenOutcome> IssueAsync(Guid callerId, ApiTokenRequest request, CancellationToken cancellationToken);
}
