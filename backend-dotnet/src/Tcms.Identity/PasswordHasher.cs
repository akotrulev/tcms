namespace Tcms.Identity;

/// <summary>
/// Password hashes as the Java <c>DelegatingPasswordEncoder</c> wrote them: <c>{bcrypt}</c> and a bcrypt hash at cost 12.
/// The prefix names the algorithm, so a future one can be added beside it; a stored value without it matches nothing.
/// </summary>
public sealed class PasswordHasher
{
    private const string BcryptPrefix = "{bcrypt}";
    private const int WorkFactor = 12;

    public string Hash(string password)
    {
        ArgumentNullException.ThrowIfNull(password);
        return BcryptPrefix + BCrypt.Net.BCrypt.HashPassword(password, WorkFactor);
    }

    /// <summary>Whether <paramref name="password"/> is the one <paramref name="encoded"/> was hashed from.</summary>
    public bool Matches(string password, string encoded)
    {
        ArgumentNullException.ThrowIfNull(password);
        ArgumentNullException.ThrowIfNull(encoded);
        if (!encoded.StartsWith(BcryptPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        try
        {
            return BCrypt.Net.BCrypt.Verify(password, encoded[BcryptPrefix.Length..]);
        }
        catch (BCrypt.Net.SaltParseException)
        {
            return false;
        }
    }
}
