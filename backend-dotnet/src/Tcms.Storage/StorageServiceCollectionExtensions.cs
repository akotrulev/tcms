using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Tcms.Tenancy;

namespace Tcms.Storage;

public static class StorageServiceCollectionExtensions
{
    /// <summary>
    /// Adds the storage module: its mappings (<c>attachment</c>) to <c>TcmsDbContext</c>'s model,
    /// <see cref="StorageOptions"/> from <c>Storage</c> (validated on start), and the three stores and the inventory as
    /// singletons. Each store probes its root when it is first built (plan 025 D37).
    /// </summary>
    public static IServiceCollection AddTcmsStorage(this IServiceCollection services)
    {
        services.RegisterModule(typeof(StorageServiceCollectionExtensions).Assembly);
        services.AddOptions<StorageOptions>().BindConfiguration(StorageOptions.SectionName).ValidateOnStart();
        services.AddSingleton<IValidateOptions<StorageOptions>, StorageOptionsValidator>();
        services.AddSingleton<IAttachmentStore, FilesystemAttachmentStore>();
        services.AddSingleton<IReportStore, FilesystemReportStore>();
        services.AddSingleton<IRawReportStore, FilesystemRawReportStore>();
        services.AddSingleton<IBlobInventory, FilesystemBlobInventory>();
        return services;
    }
}
