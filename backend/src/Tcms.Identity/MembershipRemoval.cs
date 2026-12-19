namespace Tcms.Identity;

/// <summary>What a removal came to — the Java <c>MembershipRemovalService.Removal</c>.</summary>
internal enum MembershipRemoval
{
    /// <summary>Removed, or nobody here to remove: one answer, so isolation and idempotence agree.</summary>
    Removed,

    /// <summary>The caller does not hold <c>company:members</c> in this company.</summary>
    Forbidden,

    /// <summary>The caller named themselves — a field error on <c>userId</c>.</summary>
    SelfRemoval,
}
