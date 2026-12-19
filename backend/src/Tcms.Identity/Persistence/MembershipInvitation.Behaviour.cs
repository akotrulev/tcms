namespace Tcms.Identity.Persistence;

/// <summary>
/// The Java <c>MembershipInvitation</c>'s factory and transitions. Single use rests on <see cref="ConsumedAt"/>, never on
/// the membership leaving INVITED; every change bumps <see cref="LockVersion"/>, as the Java <c>@Version</c> did, so of two
/// racing redemptions one commits and the other fails its concurrency check.
/// </summary>
public sealed partial class MembershipInvitation
{
    public static MembershipInvitation Issue(
        Guid id, Guid companyId, Guid userId, string tokenHash, DateTimeOffset expiresAt, Guid? createdBy, DateTimeOffset now) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            UserId = userId,
            TokenHash = tokenHash,
            ExpiresAt = expiresAt.UtcDateTime,
            CreatedBy = createdBy,
            CreatedAt = now.UtcDateTime,
        };

    /// <summary>Unconsumed and not yet lapsed: expiry is exclusive, as the Java's <c>now.isBefore(expiresAt)</c>.</summary>
    public bool IsRedeemable(DateTimeOffset now) => ConsumedAt is null && now.UtcDateTime < ExpiresAt;

    /// <exception cref="InvalidOperationException">Already consumed: a silent re-consume would let one token activate an
    /// account twice.</exception>
    public void Consume(DateTimeOffset now)
    {
        if (ConsumedAt is { } consumed)
        {
            throw new InvalidOperationException(
                $"Invitation {Id} was already consumed at {consumed:O}. Check IsRedeemable before consuming.");
        }

        ConsumedAt = now.UtcDateTime;
        LockVersion++;
    }
}
