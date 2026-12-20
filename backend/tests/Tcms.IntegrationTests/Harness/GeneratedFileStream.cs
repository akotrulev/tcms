namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// A file of <paramref name="length"/> bytes that is never held in memory: each byte is a function of its position, so a
/// 100 MB upload is sent without a byte array and without a file checked in (plan 035 Q1).
/// </summary>
public sealed class GeneratedFileStream(long length) : Stream
{
    /// <summary>100 MB, the largest file an upload may carry (plan 035 §2).</summary>
    public const long LargestAllowed = 104_857_600;

    public override bool CanRead => true;

    public override bool CanSeek => true;

    public override bool CanWrite => false;

    public override long Length => length;

    public override long Position { get; set; }

    public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

    public override int Read(Span<byte> buffer)
    {
        var read = (int)Math.Min(buffer.Length, Math.Max(0, length - Position));
        for (var index = 0; index < read; index++)
        {
            buffer[index] = (byte)((Position + index) % 251);
        }

        Position += read;
        return read;
    }

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        Task.FromResult(Read(buffer.AsSpan(offset, count)));

    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
        ValueTask.FromResult(Read(buffer.Span));

    public override long Seek(long offset, SeekOrigin origin) => Position = origin switch
    {
        SeekOrigin.Begin => offset,
        SeekOrigin.Current => Position + offset,
        _ => length + offset,
    };

    public override void Flush()
    {
    }

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}
