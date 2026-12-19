namespace Tcms.Identity;

/// <summary>A minted invitation secret and its stored digest. <see cref="Secret"/> is a credential: never log it.</summary>
internal sealed record InvitationToken(string Secret, string Hash)
{
    public override string ToString() => $"InvitationToken {{ Hash = {Hash} }}";
}
