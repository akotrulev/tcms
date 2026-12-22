namespace Tcms.Provisioning;

/// <summary>
/// The columns that never leave this instance inside an archive, which goes to a client, a data-protection officer or a
/// ticket. Ciphertext is dropped on the same terms as a digest.
/// </summary>
/// <remarks>
/// Enumerated, never matched by name: the four <c>content_hash</c> columns are content addresses of the client's own
/// versions, and a <c>%hash%</c> rule would destroy them. <c>ExportRedactionSweepTests</c> sweeps
/// <c>information_schema</c> and fails when a column that looks like a credential is neither here, nor in an excluded
/// table, nor kept on purpose.
/// </remarks>
internal static class ExportRedactions
{
    private static readonly Dictionary<string, IReadOnlyList<string>> DroppedColumns = new(StringComparer.Ordinal)
    {
        ["app_user"] = ["password_hash"],
        ["server_agent"] = ["key_ciphertext"],
        ["github_connection"] = ["secret"],
        ["membership_invitation"] = ["token_hash"],
        ["notification_channel"] = ["secret"],
        ["identity_provider"] = ["bind_password_encrypted", "client_secret_encrypted"],
        ["tracker_identity"] = ["refresh_token", "secret"],
    };

    /// <summary>The columns dropped from every exported row of <paramref name="table"/>, sorted.</summary>
    public static IReadOnlyList<string> DroppedFrom(string table) => DroppedColumns.GetValueOrDefault(table, []);
}
