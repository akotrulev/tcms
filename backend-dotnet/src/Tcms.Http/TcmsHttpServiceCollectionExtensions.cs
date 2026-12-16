using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Tcms.Http;

public static class TcmsHttpServiceCollectionExtensions
{
    /// <summary>The clock, the id generator, and <see cref="TcmsJson"/> on the framework's JSON options.</summary>
    public static IServiceCollection AddTcmsHttp(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<IIdGenerator, UuidV7IdGenerator>();
        services.ConfigureHttpJsonOptions(json => TcmsJson.Apply(json.SerializerOptions));
        return services;
    }
}
