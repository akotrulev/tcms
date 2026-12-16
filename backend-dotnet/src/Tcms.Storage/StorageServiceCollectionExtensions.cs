using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy;

namespace Tcms.Storage;

public static class StorageServiceCollectionExtensions
{
    /// <summary>Adds the storage module's mappings (<c>attachment</c>) to <c>TcmsDbContext</c>'s model.</summary>
    public static IServiceCollection AddTcmsStorage(this IServiceCollection services) =>
        services.RegisterModule(typeof(StorageServiceCollectionExtensions).Assembly);
}
