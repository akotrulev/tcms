namespace Tcms.IntegrationTests.Acceptance.Media;

/// <summary>Who writes a comment and who else acts on it (plan 035 TP-019, TP-021).</summary>
public static class CommentRows
{
    public static IEnumerable<TestCaseData> NotTheAuthor()
    {
        yield return Person("a Manager", world => world.Manager);
        yield return Person("a Company Admin", world => world.CompanyAdmin);
        yield return Person("another Member", world => world.Colleague);
    }

    public static IEnumerable<TestCaseData> MayDelete()
    {
        yield return Tokens("the author, a Member", flow => Pair(flow.World.Member.Session, flow.World.Member.Session));
        yield return Tokens("a Manager, of a Member's comment", flow => Pair(flow.World.Member.Session, flow.World.Manager.Session));
        yield return Tokens(
            "a Company Admin, of a Member's comment", flow => Pair(flow.World.Member.Session, flow.World.CompanyAdmin.Session));
    }

    public static IEnumerable<TestCaseData> MayNotDelete()
    {
        yield return Tokens("another Member", flow => Pair(flow.World.Member.Session, flow.World.Colleague.Session));
        yield return Tokens(
            "a CI credential, of its own comment",
            async flow =>
            {
                var credential = await flow.CiCredentialAsync();
                return (credential, credential);
            });
        yield return Tokens(
            "a CI credential, of a Member's comment",
            async flow => (flow.World.Member.Session, await flow.CiCredentialAsync()));
    }

    private static Task<(string Author, string Remover)> Pair(string author, string remover) => Task.FromResult((author, remover));

    private static TestCaseData Person(string name, Func<MediaWorld, MediaPerson> who) =>
        new TestCaseData(who).SetArgDisplayNames(name);

    private static TestCaseData Tokens(string name, Func<MediaFlow, Task<(string Author, string Remover)>> arrange) =>
        new TestCaseData(arrange).SetArgDisplayNames(name);
}
