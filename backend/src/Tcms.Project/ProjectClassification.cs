using Tcms.Http.Contract;

namespace Tcms.Project;

internal sealed class ProjectClassification(ProjectConfigurationService configuration) : IProjectClassification
{
    public Task<IReadOnlyList<ClassificationDimension>> VocabularyAsync(Guid projectId, CancellationToken cancellationToken) =>
        configuration.ClassificationOfAsync(projectId, cancellationToken);
}
