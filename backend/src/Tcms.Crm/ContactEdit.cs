namespace Tcms.Crm;

/// <summary>A contact's fields as the row takes them — the Java <c>ContactEdit</c>.</summary>
internal sealed record ContactEdit(string Name, string? Role, string? Email, string? Phone)
{
    /// <param name="name">The body's name, already found to be non-blank.</param>
    public static ContactEdit Of(ClientContactBody body, string name) => new(
        name.Trim(), TextFields.BlankToNull(body.Role), TextFields.BlankToNull(body.Email), TextFields.BlankToNull(body.Phone));
}
