using Tcms.Identity;

namespace Tcms.IntegrationTests.Harness;

/// <summary>What a social provider asserts in the Java tests' fixture: the subject, <c>{subject}@social.test</c>, "Somebody".</summary>
public static class SocialClaimsBuilder
{
    public static SocialClaims For(string subject) => new(subject, $"{subject}@social.test", "Somebody");
}
