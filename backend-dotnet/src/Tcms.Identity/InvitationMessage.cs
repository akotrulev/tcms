namespace Tcms.Identity;

/// <summary>
/// One invitation mail. <see cref="AcceptUrl"/> is the single-use activation link — the one place a live token
/// legitimately travels — so it reaches no log, audit row, span or error message; <see cref="ToString"/> leaves it out.
/// </summary>
internal sealed record InvitationMessage(
    string ToEmail, string ToDisplayName, string CompanyName, string AcceptUrl, DateTimeOffset ExpiresAt)
{
    public override string ToString() => $"InvitationMessage {{ CompanyName = {CompanyName} }}";
}
