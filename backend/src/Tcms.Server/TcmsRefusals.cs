using Tcms.Http;

namespace Tcms.Server;

/// <summary>
/// How a refusal no endpoint worded becomes a response: an exception, an unreadable body, an unmatched route. One place for
/// the host to compose it and for a test to compose the same thing over endpoints of its own, with no database.
/// </summary>
public static class TcmsRefusals
{
    public static IServiceCollection AddTcmsRefusals(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddExceptionHandler<TcmsExceptionHandler>();
        services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);
        return services;
    }

    public static IApplicationBuilder UseTcmsRefusals(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        app.UseExceptionHandler(new ExceptionHandlerOptions
        {
            ExceptionHandler = httpContext => ContainerProblems.For(StatusCodes.Status500InternalServerError)
                .ExecuteAsync(httpContext),
        });
        app.UseStatusCodePages(ContainerProblemPages.WriteAsync);
        return app;
    }
}
