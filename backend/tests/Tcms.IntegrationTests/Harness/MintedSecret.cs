namespace Tcms.IntegrationTests.Harness;

/// <summary>A credential's plaintext, its stored digest (hex SHA-256), and the prefix a list shows.</summary>
public sealed record MintedSecret(string Secret, string Hash, string Prefix);
