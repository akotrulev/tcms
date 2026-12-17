namespace Tcms.Identity.Persistence;

/// <summary>The values of <c>app_user.status</c> — the Java <c>UserStatus</c>, as constants over the scaffolded column.</summary>
public static class UserStatus
{
    public const string Invited = "INVITED";

    public const string Active = "ACTIVE";

    /// <summary>Never deleted: authorship in versions and audit survives the account.</summary>
    public const string Deactivated = "DEACTIVATED";
}
