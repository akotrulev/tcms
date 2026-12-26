using System.Net;
using System.Text;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// An outbound server that has the request and does not answer until <see cref="Answer"/> is called. It sits last in the
/// client's handler chain and sends nothing on, so the primary handler stays the one the harness can tell to trust its root.
/// </summary>
public sealed class HeldHandler : DelegatingHandler
{
    private readonly SemaphoreSlim reached = new(0);
    private readonly SemaphoreSlim answered = new(0);

    /// <summary>Completes when the backend's call has arrived.</summary>
    public Task WaitUntilReachedAsync(CancellationToken cancellationToken) => reached.WaitAsync(cancellationToken);

    public void Answer() => answered.Release();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        reached.Release();
        await answered.WaitAsync(cancellationToken);
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{}", Encoding.UTF8, "application/json") };
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            reached.Dispose();
            answered.Dispose();
        }

        base.Dispose(disposing);
    }
}
