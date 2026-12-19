namespace Tcms.Identity;

/// <summary>
/// A minted API-token secret — the Java <c>ApiTokenSecrets.NewSecret</c>. <see cref="Secret"/> is shown once, in the
/// creation answer; only <see cref="Hash"/> and <see cref="Prefix"/> are stored.
/// </summary>
public sealed record ApiTokenSecret(string Secret, string Hash, string Prefix)
{
    /// <summary>Never the secret: a record's generated <c>ToString</c> would put it in any log that formats this.</summary>
    public override string ToString() => $"ApiTokenSecret {{ Prefix = {Prefix} }}";
}
