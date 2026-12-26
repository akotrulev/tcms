namespace Tcms.Tenancy.Persistence;

/// <summary>
/// The request body, giving the request's connection back before every read: the bytes arrive at the sender's pace. A JSON
/// body is bound before the first query, so this is for the bodies an endpoint reads itself after one, uploads above all.
/// </summary>
internal sealed class ReleasingRequestBody(Stream inner, RequestConnection connection) : Stream
{
    public override bool CanRead => inner.CanRead;

    public override bool CanSeek => inner.CanSeek;

    public override bool CanWrite => false;

    public override long Length => inner.Length;

    public override long Position
    {
        get => inner.Position;
        set => inner.Position = value;
    }

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        await connection.GiveBackAsync();
        return await inner.ReadAsync(buffer, cancellationToken);
    }

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    public override int Read(byte[] buffer, int offset, int count)
    {
        connection.GiveBack();
        return inner.Read(buffer, offset, count);
    }

    public override long Seek(long offset, SeekOrigin origin) => inner.Seek(offset, origin);

    public override void Flush()
    {
    }

    public override void SetLength(long value) => throw new NotSupportedException("A request body is read only.");

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException("A request body is read only.");
}
