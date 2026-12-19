namespace Tcms.Crm;

/// <summary>
/// The stored <c>client.status</c> values — the Java <c>ClientStatus</c>. <c>ARCHIVED</c> is not a soft delete: it hides a client from
/// the default list and the project picker, and is what a refused delete points at (018 D-k).
/// </summary>
internal static class ClientStatuses
{
    public const string Active = "ACTIVE";
    public const string Archived = "ARCHIVED";

    public static bool IsKnown(string status) => status is Active or Archived;
}
