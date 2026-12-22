using Tcms.Http.Contract;

namespace Tcms.Project;

/// <summary>
/// A project's classification vocabulary — the dimensions that apply to it (the company's shared axes and its own Area and Audience
/// tree) with their live values — for a module that renders or filters by them. <c>Tcms.Repository</c> reads it for the case
/// list's Area, Test Type and Test Level filters and for the names a case shows.
/// </summary>
/// <remarks>
/// Ungated: the caller has already passed the project read gate for <c>projectId</c>, and asking again would cost a second
/// permission evaluation for the same answer. The gated read is <c>GET /projects/{projectId}/classification</c>.
/// </remarks>
public interface IProjectClassification
{
    Task<IReadOnlyList<ClassificationDimension>> VocabularyAsync(Guid projectId, CancellationToken cancellationToken);
}
