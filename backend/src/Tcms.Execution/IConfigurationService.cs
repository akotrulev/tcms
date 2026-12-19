using ConfigurationView = Tcms.Http.Contract.Configuration;

namespace Tcms.Execution;

/// <summary>A project's configurations. Public so the host's <c>seed-demo-data</c> writes through it (plan 033 D14).</summary>
public interface IConfigurationService
{
    Task<IReadOnlyList<ConfigurationView>?> ListAsync(Guid userId, Guid projectId, CancellationToken cancellationToken);
}
