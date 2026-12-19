using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Tcms.Documentation.Artifacts;
using Tcms.Documentation.Attachments;
using Tcms.Documentation.Links;
using Tcms.Documentation.Pages;
using Tcms.Documentation.Plans;
using Tcms.Project;
using Tcms.Tenancy;

namespace Tcms.Documentation;

public static class DocumentationServiceCollectionExtensions
{
    /// <summary>
    /// Adds the Java <c>documentation</c> module: its six mappings on <c>TcmsDbContext</c>'s model, the services of pages, links,
    /// plan documents, the artifact register and page files, the handler that links an accepted proposal, and the document <see cref="IReviewSubjectDirectory"/> and <see cref="IReviewImpactSource"/> <c>Tcms.Project</c> resolves as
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
        services.AddScoped<IDocPageWriteService>(provider => provider.GetRequiredService<DocPageWriteService>());
        services.AddScoped<LinkAudit>();
        services.AddScoped<LinkTrace>();
        services.AddScoped<BlockLinkService>();
        services.AddScoped<ExternalLinkService>();
        services.AddScoped<IssueLinkService>();
        services.AddScoped<PlanFacts>();
        services.AddScoped<PlanDocumentService>();
        services.AddScoped<WriteSpan>();
        services.AddScoped<ReportFacts>();
        services.AddScoped<ArtifactFiles>();
        services.AddScoped<ArtifactViews>();
        services.AddScoped<ArtifactService>();
        services.AddScoped<ArtifactWriteService>();
        services.AddScoped<IArtifactWriteService>(provider => provider.GetRequiredService<ArtifactWriteService>());
        services.AddScoped<DocPageAttachmentService>();
        services.AddOutboxHandler<ProposalAcceptedPayload, LinkAcceptedProposal>(OutboxEvents.ProposalAccepted);
        return services;
    }
}
