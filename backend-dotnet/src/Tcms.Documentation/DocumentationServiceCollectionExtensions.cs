using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Tcms.Documentation.Pages;
using Tcms.Project;
using Tcms.Tenancy;

namespace Tcms.Documentation;

public static class DocumentationServiceCollectionExtensions
{
    /// <summary>
    /// Adds the Java <c>documentation</c> module: its six mappings on <c>TcmsDbContext</c>'s model, the documentation-page services,
    /// and the document <see cref="IReviewSubjectDirectory"/> and <see cref="IReviewImpactSource"/> <c>Tcms.Project</c> resolves as
    /// <c>IEnumerable&lt;T&gt;</c>.
    /// </summary>
    public static IServiceCollection AddTcmsDocumentation(this IServiceCollection services)
    {
        services.RegisterModule(typeof(DocumentationServiceCollectionExtensions).Assembly);
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IReviewSubjectDirectory, DocReviewSubjects>());
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IReviewImpactSource, DocReviewImpact>());
        services.AddScoped<ProjectScope>();
        services.AddScoped<CatalogueFacts>();
        services.AddScoped<BlockLinks>();
        services.AddScoped<PageAttachments>();
        services.AddScoped<PageVersions>();
        services.AddScoped<DocPageService>();
        services.AddScoped<DocPageWriteService>();
        return services;
    }
}
