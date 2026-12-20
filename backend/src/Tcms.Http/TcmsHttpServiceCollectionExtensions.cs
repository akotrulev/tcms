using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Tcms.Http;

public static class TcmsHttpServiceCollectionExtensions
{
    /// <summary>
    /// The clock (<see cref="MicrosecondTimeProvider"/> over the system clock), the id generator, and
    /// <see cref="TcmsJson"/> on the framework's JSON options.
    /// </summary>
    public static IServiceCollection AddTcmsHttp(this IServiceCollection services)
    {
        services.TryAddSingleton<TimeProvider>(new MicrosecondTimeProvider(TimeProvider.System));
        services.TryAddSingleton<IIdGenerator, UuidV7IdGenerator>();
        services.ConfigureHttpJsonOptions(json => TcmsJson.Apply(json.SerializerOptions));
        return services;
    }
}
