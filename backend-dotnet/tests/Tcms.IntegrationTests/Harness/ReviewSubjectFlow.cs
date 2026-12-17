using Microsoft.Extensions.DependencyInjection;
using Tcms.Project;
using Tcms.Tenancy;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The review subject port as the host resolves it (plan 026 Q6): every registered <see cref="IReviewSubjectDirectory"/>,
/// and one of them asked inside a DI scope set to a company — how a notification handler asks.
/// </summary>
public sealed class ReviewSubjectFlow(TcmsAppFactory host)
{
    /// <summary>How many registered directories claim <paramref name="subjectType"/>.</summary>
    public int DirectoriesClaiming(ReviewSubjectType subjectType)
    {
        using var scope = host.Services.CreateScope();
        return scope.ServiceProvider.GetServices<IReviewSubjectDirectory>().Count(directory => directory.SubjectType == subjectType);
    }

    /// <summary>The one directory for <paramref name="subjectType"/>, asked about <paramref name="subjectId"/> in <paramref name="companyId"/>.</summary>
    public async Task<ReviewSubject?> DescribeAsync(
        Guid companyId, ReviewSubjectType subjectType, Guid projectId, Guid subjectId, CancellationToken cancellationToken)
    {
        await using var scope = host.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(companyId);
        var directory = scope.ServiceProvider.GetServices<IReviewSubjectDirectory>().Single(candidate => candidate.SubjectType == subjectType);
        return await directory.DescribeAsync(projectId, subjectId, cancellationToken);
    }
}
