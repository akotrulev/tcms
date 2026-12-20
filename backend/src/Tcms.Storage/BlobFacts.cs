namespace Tcms.Storage;

/// <summary>What was written: the length and the SHA-256, lowercase hex, of exactly the bytes in the file.</summary>
public sealed record BlobFacts(long SizeBytes, string Checksum);
