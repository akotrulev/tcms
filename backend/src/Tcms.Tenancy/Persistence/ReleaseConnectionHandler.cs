namespace Tcms.Tenancy.Persistence;

/// <summary>
/// Gives the request's connection back before an outbound call. <c>AddTcmsTenancy</c> puts it on every client
/// <see cref="IHttpClientFactory"/> builds, so a new client has it without saying so.
/// </summary>
internal sealed class ReleaseConnectionHandler : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        await RequestConnection.ReleaseAsync();
        return await base.SendAsync(request, cancellationToken);
    }

    protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        RequestConnection.Release();
        return base.Send(request, cancellationToken);
    }
}
