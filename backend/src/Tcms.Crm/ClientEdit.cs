namespace Tcms.Crm;

/// <summary>A client's fields as the row takes them — the Java <c>ClientEdit</c>. A status left out is <c>ACTIVE</c>.</summary>
internal sealed record ClientEdit(
    string Name, string? Location, string? Industry, string? Notes, string Status, Guid? AccountManagerId)
{
    /// <param name="name">The body's name, already found to be non-blank.</param>
    public static ClientEdit Of(ClientBody body, string name) => new(
        name.Trim(),
        TextFields.BlankToNull(body.Location),
        TextFields.BlankToNull(body.Industry),
        TextFields.BlankToNull(body.Notes),
        body.Status ?? ClientStatuses.Active,
        body.AccountManagerId);
}
