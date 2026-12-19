using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Tcms.Http.Contract;
using Tcms.Tracker.Imports;

namespace Tcms.Tracker.UnitTests.Imports;

/// <summary>The module's own sources, client settings and guard, with only the transport replaced.</summary>
internal sealed class SourceUnderTest : IDisposable
{
    private readonly ServiceProvider provider;

    public SourceUnderTest(Action<ImportSettings>? configure = null)
    {
        provider = TrackerServices.Build(services =>
        {
            services.AddHttpClient(ImportHttp.ClientName).ConfigurePrimaryHttpMessageHandler(() => Stub);
            if (configure is not null)
            {
                services.Configure(configure);
            }
        });
    }

    public StubSource Stub { get; } = new();

    public ImportSettings Settings => provider.GetRequiredService<IOptions<ImportSettings>>().Value;

    public HttpClient Client() =>
        provider.GetRequiredService<IHttpClientFactory>().CreateClient(ImportHttp.ClientName);

    public ImportSources Sources => provider.GetRequiredService<ImportSources>();

    public IImportSource For(ImportProvider asked) =>
        provider.GetServices<IImportSource>().Single(source => source.Supports(asked));

    public void Dispose()
    {
        provider.Dispose();
        Stub.Dispose();
    }
}
