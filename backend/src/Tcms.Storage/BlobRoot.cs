using System.Buffers;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Http;

namespace Tcms.Storage;

/// <summary>
/// Bytes under one directory on the box — the Java <c>FilesystemBlobStore</c>, the body all three filesystem
/// stores hold, written once. Every key is resolved to a full path first and refused when that path is outside the
/// root, so the check sees the path that would be opened, never the string that was asked for.
/// </summary>
/// <remarks>
/// <para>Not registered in DI: each store builds its own from its own option. Three registrations of one type would
/// make "which root am I holding" a qualifier, and getting it wrong writes evidence under the reports root with no
/// error — the reason the stores are three types.</para>
/// <para><see cref="Kind"/> names the root in every failure: the roots are configured apart because their loss costs
/// differ, so an operator reading "could not store" has to be told which one is full or gone.</para>
/// </remarks>
internal sealed class BlobRoot
{
    /// <summary>The most of an upload held in memory at once.</summary>
    internal const int ChunkBytes = 81920;

    private readonly string rootWithSeparator;

    /// <summary>Creates the directory if it is missing, and refuses one it cannot create or write.</summary>
    /// <exception cref="InvalidOperationException">The root is unusable; the message names the path and the fix.</exception>
    public BlobRoot(string directory, string kind)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        ArgumentException.ThrowIfNullOrWhiteSpace(kind);
        RootPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
        Kind = kind;
        rootWithSeparator = Path.EndsInDirectorySeparator(RootPath) ? RootPath : RootPath + Path.DirectorySeparatorChar;
        if (Unusable(RootPath, kind) is { } reason)
        {
            throw new InvalidOperationException(reason);
        }
    }

    /// <summary>The root as a full path, without a trailing separator.</summary>
    public string RootPath { get; }

    /// <summary>What these bytes are — <c>evidence</c>, <c>report</c>, <c>raw report</c> — for the failure messages.</summary>
    public string Kind { get; }

    /// <summary>Writes <paramref name="bytes"/> under <paramref name="key"/>, replacing anything already there.</summary>
    public async Task PutAsync(string key, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken)
    {
        var target = Resolve(key);
        try
        {
            Directory.CreateDirectory(ParentOf(target));
            await File.WriteAllBytesAsync(target, bytes, cancellationToken);
        }
        catch (IOException failure)
        {
            throw new IOException($"Could not store {Kind} bytes under {key}.", failure);
        }
        catch (UnauthorizedAccessException failure)
        {
            throw new IOException($"Could not store {Kind} bytes under {key}.", failure);
        }
    }

    /// <summary>
    /// Writes <paramref name="content"/> to a temporary file in the root's own directory, so the move under
    /// <paramref name="key"/> is a rename on one filesystem and never a copy. A failure leaves no file.
    /// </summary>
    public async Task<StagedBlob> StageAsync(string key, Stream content, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);
        var target = Resolve(key);
        var temporary = Path.Combine(RootPath, $".tcms-upload-{Path.GetRandomFileName()}");
        var failure = $"Could not store {Kind} bytes under {key}.";
        var staged = false;
        try
        {
            var written = await WriteHashingAsync(content, temporary, cancellationToken);
            staged = true;
            return new StagedBlob(written, temporary, target, failure);
        }
        catch (IOException exception) when (exception is not BadHttpRequestException)
        {
            throw new IOException(failure, exception);
        }
        catch (UnauthorizedAccessException exception)
        {
            throw new IOException(failure, exception);
        }
        finally
        {
            if (!staged)
            {
                File.Delete(temporary);
            }
        }
    }

    /// <summary>
    /// The bytes under <paramref name="key"/>, or null when it names no file. The size is read from the open handle,
    /// so it is the length of exactly the bytes the stream will yield.
    /// </summary>
    public StoredBlob? Open(string key)
    {
        var source = Resolve(key);
        if (!File.Exists(source))
        {
            return null;
        }

        return Guard($"Could not read {Kind} bytes under {key}.", () =>
        {
            var stream = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.Asynchronous);
            return new StoredBlob(stream, stream.Length);
        });
    }

    /// <summary>The stored length, with no handle opened; null when <paramref name="key"/> names no file.</summary>
    public long? Size(string key)
    {
        var source = Resolve(key);
        return File.Exists(source) ? Guard($"Could not size {Kind} bytes under {key}.", () => new FileInfo(source).Length) : null;
    }

    /// <summary>
    /// Removes the file. A key naming nothing is not an error: a retry of a half-finished delete must not fail on bytes
    /// that are absent because the first attempt removed them.
    /// </summary>
    public void Delete(string key)
    {
        var target = Resolve(key);
        if (File.Exists(target))
        {
            Guard($"Could not delete {Kind} bytes under {key}.", () =>
            {
                File.Delete(target);
                return true;
            });
        }
    }

    /// <summary>Whether a file is stored under <paramref name="key"/>; a directory is not one.</summary>
    public bool Exists(string key) => File.Exists(Resolve(key));

    /// <summary>
    /// Copies one key's bytes to another, replacing the destination; false — and nothing written — when the source
    /// names no file. Both keys are resolved first, so the destination, the end that writes, is guarded too.
    /// </summary>
    public bool Copy(string from, string to)
    {
        var source = Resolve(from);
        var target = Resolve(to);
        if (!File.Exists(source))
        {
            return false;
        }

        return Guard($"Could not copy {Kind} bytes from {from} to {to}.", () =>
        {
            Directory.CreateDirectory(ParentOf(target));
            File.Copy(source, target, overwrite: true);
            return true;
        });
    }

    /// <summary>
    /// Every key under <paramref name="prefix"/>, sorted ordinally so two runs agree, spelled with <c>/</c> whatever
    /// the platform so a key that comes out is the string that went in. Empty when the prefix names no directory: a
    /// company that has uploaded nothing is a normal company.
    /// </summary>
    public IReadOnlyList<string> List(string prefix)
    {
        var directory = Resolve(prefix);
        if (!Directory.Exists(directory))
        {
            return [];
        }

        return Guard($"Could not list {Kind} bytes under {prefix}.", () => Directory
            .EnumerateFiles(directory, "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(RootPath, file).Replace(Path.DirectorySeparatorChar, '/'))
            .Order(StringComparer.Ordinal)
            .ToList());
    }

    /// <summary>
    /// The full path for <paramref name="key"/>, refused when it resolves outside the root. <c>..</c> segments, an
    /// absolute key and any other spelling are judged by where they land, after <see cref="Path.GetFullPath(string)"/>
    /// has collapsed them.
    /// </summary>
    /// <exception cref="ArgumentException">The key resolves outside the root.</exception>
    public string Resolve(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        var resolved = Path.GetFullPath(Path.Combine(RootPath, key));
        if (resolved != RootPath && !resolved.StartsWith(rootWithSeparator, StringComparison.Ordinal))
        {
            throw new ArgumentException($"Storage key resolves outside the {Kind} storage root.", nameof(key));
        }

        return resolved;
    }

    /// <summary>
    /// Why <paramref name="root"/> cannot hold blobs, or null when it can: created if missing, then proven writable by
    /// creating a file in it.
    /// </summary>
    /// <remarks>
    /// The failure this exists for arrives otherwise at the first upload, as a 500 on a container that reported
    /// healthy — twice in the Java's live passes. A bind mount takes the host directory's ownership and ignores the
    /// image's, so the image creating the directories proves nothing about production. The message names the path and
    /// the <c>chown</c>, because that is the fix.
    /// </remarks>
    internal static string? Unusable(string root, string kind)
    {
        try
        {
            Directory.CreateDirectory(root);
        }
        catch (IOException)
        {
            return Unusable(root, kind, "could not be created");
        }
        catch (UnauthorizedAccessException)
        {
            return Unusable(root, kind, "could not be created");
        }

        try
        {
            using var probe = new FileStream(
                Path.Combine(root, ".tcms-write-probe"),
                FileMode.Create,
                FileAccess.Write,
                FileShare.ReadWrite | FileShare.Delete,
                1,
                FileOptions.DeleteOnClose);
        }
        catch (IOException)
        {
            return Unusable(root, kind, "exists but is not writable");
        }
        catch (UnauthorizedAccessException)
        {
            return Unusable(root, kind, "exists but is not writable");
        }

        return null;
    }

    private static async Task<BlobFacts> WriteHashingAsync(Stream content, string path, CancellationToken cancellationToken)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var chunk = ArrayPool<byte>.Shared.Rent(ChunkBytes);
        try
        {
            var options = new FileStreamOptions
            {
                Mode = FileMode.CreateNew,
                Access = FileAccess.Write,
                Share = FileShare.None,
                BufferSize = 0,
                Options = FileOptions.Asynchronous,
            };
            await using var file = new FileStream(path, options);
            long size = 0;
            int read;
            while ((read = await content.ReadAsync(chunk.AsMemory(0, ChunkBytes), cancellationToken)) > 0)
            {
                hash.AppendData(chunk, 0, read);
                await file.WriteAsync(chunk.AsMemory(0, read), cancellationToken);
                size += read;
            }

            return new BlobFacts(size, Convert.ToHexStringLower(hash.GetHashAndReset()));
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(chunk);
        }
    }

    private static string Unusable(string root, string kind, string what) =>
        $"The {kind} storage root {root} {what}. The application runs as UID 10001 and cannot fix this itself. "
        + $"On the host: mkdir -p {root} && chown -R 10001:10001 the tcms storage directory. "
        + "Refusing it now, rather than answering 500 at the first write.";

    private static string ParentOf(string path) => Path.GetDirectoryName(path) ?? path;

    private static T Guard<T>(string failure, Func<T> operation)
    {
        try
        {
            return operation();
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
}
