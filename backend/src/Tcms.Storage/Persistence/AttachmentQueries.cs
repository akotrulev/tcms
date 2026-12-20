namespace Tcms.Storage.Persistence;

/// <summary>
/// The Java <c>AttachmentRepository</c>'s typed reads, over <c>db.Set&lt;Attachment&gt;()</c>: the owner is an
/// <see cref="AttachmentOwner"/>, so no caller writes the column's string and a typo is a compile error rather than
/// zero rows.
/// </summary>
public static class AttachmentQueries
{
    /// <summary>
    /// Everything attached to any of <paramref name="ownerIds"/>, oldest first; the version-7 id breaks a tie. Plural on purpose, with no singular
    /// sibling: a bulk render reads all its owners in one query, and a per-owner method is what a loop reaches for.
    /// </summary>
    public static IQueryable<Attachment> OwnedBy(
        this IQueryable<Attachment> attachments, AttachmentOwner owner, IReadOnlyCollection<Guid> ownerIds)
    {
        ArgumentNullException.ThrowIfNull(ownerIds);
        var ownerType = owner.ColumnValue();
        return attachments
            .Where(attachment => attachment.OwnerType == ownerType && ownerIds.Contains(attachment.OwnerId))
            .OrderBy(attachment => attachment.CreatedAt)
            .ThenBy(attachment => attachment.Id);
    }

    /// <summary>
    /// One attachment of one owner. Both halves are load-bearing: an id alone would let
    /// <c>/cases/{a}/attachments/{belongs-to-b}</c> serve or delete another case's file.
    /// </summary>
    public static IQueryable<Attachment> OwnedById(
        this IQueryable<Attachment> attachments, AttachmentOwner owner, Guid ownerId, Guid id)
    {
        var ownerType = owner.ColumnValue();
        return attachments.Where(attachment =>
            attachment.Id == id && attachment.OwnerType == ownerType && attachment.OwnerId == ownerId);
    }
}
