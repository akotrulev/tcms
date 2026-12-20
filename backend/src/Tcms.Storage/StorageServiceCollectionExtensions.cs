using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Tcms.Tenancy;

namespace Tcms.Storage;

public static class StorageServiceCollectionExtensions
{
    /// <summary>
    /// Adds the storage module: its mappings (<c>attachment</c>) to <c>TcmsDbContext</c>'s model,
    /// <see cref="StorageOptions"/> from <c>Storage</c> (validated on start), the three stores, the inventory and the disk
    /// reading as singletons, and <see cref="StorageUsage"/> scoped. <see cref="StorageRootProbe"/> builds the three stores when the host starts, so an unwritable root refuses the
    /// start (plan 027 D8, which reverses 025 D37's probe on first resolution).
    /// </summary>
    public static IServiceCollection AddTcmsStorage(this IServiceCollection services)
    {
        services.RegisterModule(typeof(StorageServiceCollectionExtensions).Assembly);
        services.AddOptions<StorageOptions>().BindConfiguration(StorageOptions.SectionName).ValidateOnStart();
        services.AddSingleton<IValidateOptions<StorageOptions>, StorageOptionsValidator>();
        services.AddSingleton<IDiskSpace, FilesystemDiskSpace>();
        services.AddSingleton<IAttachmentStore, FilesystemAttachmentStore>();
        services.AddSingleton<IReportStore, FilesystemReportStore>();
        services.AddSingleton<IRawReportStore, FilesystemRawReportStore>();
        services.AddSingleton<IBlobInventory, FilesystemBlobInventory>();
        services.AddScoped<StorageUsage>();
        services.AddHostedService<StorageRootProbe>();
        return services;
    }
}
