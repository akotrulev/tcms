namespace Tcms.Storage;

/// <summary>
/// Bytes written and hashed beside the key they are for, and not yet under it. <see cref="Publish"/> moves them there in one rename;
/// disposing removes whatever was not published, so a write that fails anywhere leaves nothing. <b>The caller disposes it.</b>
/// </summary>
public sealed class StagedBlob : IDisposable
{
    private readonly string temporary;
    private readonly string target;
    private readonly string failure;

    internal StagedBlob(BlobFacts written, string temporary, string target, string failure)
    {
        Written = written;
        this.temporary = temporary;
        this.target = target;
        this.failure = failure;
    }

    public BlobFacts Written { get; }

    /// <summary>Moves the bytes under their key, replacing anything already there.</summary>
    /// <exception cref="IOException">The move failed; the key holds what it held before.</exception>
    public void Publish()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(target) ?? target);
            File.Move(temporary, target, overwrite: true);
        }
        catch (IOException exception)
        {
            throw new IOException(failure, exception);
        }
        catch (UnauthorizedAccessException exception)
        {
            throw new IOException(failure, exception);
        }
    }

    public void Dispose() => File.Delete(temporary);
}
