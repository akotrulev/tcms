using Tcms.Http;

namespace Tcms.Server;

/// <summary>
/// The composition root: the services, the middleware and the endpoint table, built and not started —
/// so a test can read the endpoint table without Kestrel.
/// </summary>
public static class TcmsApp
{
    /// <summary>The contract's <c>servers</c> url. Its paths do not repeat it.</summary>
    public const string ApiPrefix = "/api/v1";

    public static async Task<WebApplication> BuildAsync(string[] args, CancellationToken cancellationToken)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.Services.AddTcmsHttp();
        builder.Services.AddExceptionHandler<TcmsExceptionHandler>();
        builder.Services.AddHealthChecks();
        builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);

        var app = builder.Build();
        app.UseExceptionHandler(new ExceptionHandlerOptions
        {
            ExceptionHandler = httpContext => ContainerProblems.For(StatusCodes.Status500InternalServerError)
                .ExecuteAsync(httpContext),
        });
        app.UseStatusCodePages(ContainerProblemPages.WriteAsync);
        app.MapTcmsHealth();
        app.MapGroup(ApiPrefix)
            .MapContractStubs(await ContractDocument.LoadEmbeddedAsync(cancellationToken));
        return app;
    }
}
