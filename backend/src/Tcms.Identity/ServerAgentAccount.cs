namespace Tcms.Identity;

/// <summary>
/// The one seeded account every server agent acts as (<c>V24</c>, plan 039). It is nobody's: it has no password and no
/// membership, cannot sign in, be invited or be granted anything, and reaches only the project its token row names.
/// </summary>
public static class ServerAgentAccount
{
    public static readonly Guid UserId = new("10000000-0000-4000-8000-0000000000a1");

    public const string Email = "server-agent@system.invalid";
}
