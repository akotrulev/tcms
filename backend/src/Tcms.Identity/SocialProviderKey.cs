namespace Tcms.Identity;

/// <summary>
/// The instance-level social sign-in providers — the Java <c>SocialProviderKey</c>. A closed set and not an
/// <c>identity_provider</c> row: these authorities vouch for people, not companies. Stored as the upper-case name
/// (<c>GITHUB</c>, <c>GITLAB</c>, <c>GOOGLE</c>; <c>ck_user_social_identity_provider</c>).
/// </summary>
public enum SocialProviderKey
{
    Github,
    Gitlab,
    Google,
}
