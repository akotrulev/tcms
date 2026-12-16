namespace Tcms.Storage;

/// <summary>
/// Bytes on their way out, with the length the response needs in front of them. A stream, so a download never
/// holds the whole file in memory; the size alongside, because <c>Content-Length</c> is written before the body and
/// asking the stream would consume it. <b>The caller disposes it</b> — a file handle is the one resource here that
/// nothing else closes.
/// </summary>
public sealed class StoredBlob(Stream content, long size) : IDisposable, IAsyncDisposable
{
    public Stream Content { get; } = content;

    public long Size { get; } = size;

    public void Dispose() => Content.Dispose();

    public ValueTask DisposeAsync() => Content.DisposeAsync();
}
