using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Tcms.Project;
using Tcms.Tenancy;

namespace Tcms.Repository;

public static class RepositoryServiceCollectionExtensions
{
    /// <summary>
    /// Adds the Java <c>repository</c> module: its nineteen mappings on <c>TcmsDbContext</c>'s model and the case and suite
    /// <see cref="IReviewSubjectDirectory"/> implementations <c>Tcms.Project</c> resolves as <c>IEnumerable&lt;T&gt;</c>.
    /// </summary>
    public static IServiceCollection AddTcmsRepository(this IServiceCollection services)
    {
        services.RegisterModule(typeof(RepositoryServiceCollectionExtensions).Assembly);
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IReviewSubjectDirectory, CaseReviewSubjects>());
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IReviewSubjectDirectory, SuiteReviewSubjects>());
        return services;
    }
}
