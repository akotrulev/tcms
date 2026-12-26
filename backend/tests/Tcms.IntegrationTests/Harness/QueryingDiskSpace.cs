using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Storage;
using Tcms.Tenancy.Persistence;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// A roomy disk that queries the request's own context when asked. The upload filter asks before the handler reads the
/// form, so this stands for any filter that queries before the body is read.
/// </summary>
public sealed class QueryingDiskSpace(IHttpContextAccessor requests) : IDiskSpace, IDisposable
{
    private readonly SemaphoreSlim asked = new(0);

    /// <summary>Completes when an upload's query has run.</summary>
    public Task WaitUntilAskedAsync(CancellationToken cancellationToken) => asked.WaitAsync(cancellationToken);

    public void Dispose() => asked.Dispose();

    public long FreeBytes
    {
        get
        {
            if (requests.HttpContext is { } request)
            {
                _ = request.RequestServices.GetRequiredService<TcmsDbContext>().Set<Company>().AsNoTracking().Count();
                asked.Release();
            }

            return TotalBytes;
        }
    }

    public long TotalBytes => 1L << 40;
}
