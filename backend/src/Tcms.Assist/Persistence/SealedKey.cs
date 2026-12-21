namespace Tcms.Assist.Persistence;

/// <summary>A model key as it is stored: encrypted, beside the four characters that tell it apart.</summary>
public sealed record SealedKey(byte[] Ciphertext, string Hint);
