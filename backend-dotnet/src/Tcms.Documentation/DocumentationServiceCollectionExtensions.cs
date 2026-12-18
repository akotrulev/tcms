using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy;

namespace Tcms.Documentation;

public static class DocumentationServiceCollectionExtensions
{
    /// <summary>Adds the Java <c>documentation</c> module: its six mappings on <c>TcmsDbContext</c>'s model.</summary>
    public static IServiceCollection AddTcmsDocumentation(this IServiceCollection services) =>
        services.RegisterModule(typeof(DocumentationServiceCollectionExtensions).Assembly);
}
