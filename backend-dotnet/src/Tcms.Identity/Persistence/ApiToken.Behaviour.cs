namespace Tcms.Identity.Persistence;

/// <summary>The Java <c>ApiToken</c>'s lifecycle questions, asked on the policed row inside its company.</summary>
public sealed partial class ApiToken
{
    /// <summary>Not revoked and not expired at <paramref name="now"/>.</summary>
    public bool IsUsable(DateTimeOffset now) =>
        RevokedAt is null && (ExpiresAt is not { } expires || now.UtcDateTime < expires);

    /// <summary>
    /// Records a use at <paramref name="now"/> unless the last one is younger than <paramref name="resolution"/>, so a busy
    /// CI token writes its row once per window rather than once per request.
    /// </summary>
    /// <returns>Whether the row changed and needs saving.</returns>
    public bool MarkUsed(DateTimeOffset now, TimeSpan resolution)
    {
        if (LastUsedAt is { } last && last.Add(resolution) > now.UtcDateTime)
        {
            return false;
        }

        LastUsedAt = now.UtcDateTime;
        return true;
    }
}
