using System.Net;

namespace Tcms.IntegrationTests.Harness;

/// <summary>A request body whose first bytes are sent and whose rest waits for <see cref="SendTheRest"/>.</summary>
public sealed class HeldContent : HttpContent
{
    private readonly ReadOnlyMemory<byte> body;
    private readonly SemaphoreSlim rest = new(0);

    public HeldContent(ReadOnlyMemory<byte> body, string contentType)
    {
        this.body = body;
        Headers.TryAddWithoutValidation("Content-Type", contentType);
    }

    public void SendTheRest() => rest.Release();

    protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context)
    {
        ArgumentNullException.ThrowIfNull(stream);
        await stream.WriteAsync(body[..(body.Length / 2)]);
        await stream.FlushAsync();
        await rest.WaitAsync();
        await stream.WriteAsync(body[(body.Length / 2)..]);
    }

    protected override bool TryComputeLength(out long length)
    {
        length = body.Length;
        return true;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            rest.Dispose();
        }

        base.Dispose(disposing);
    }
}
