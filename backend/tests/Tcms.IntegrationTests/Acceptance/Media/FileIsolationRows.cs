namespace Tcms.IntegrationTests.Acceptance.Media;

/// <summary>The addresses that must not serve a file, and the foreign files nobody may pull into Media (plan 035 TP-058, TP-059).</summary>
public static class FileIsolationRows
{
    public static IEnumerable<TestCaseData> HiddenFiles()
    {
        yield return Address(
            "another company's Member, at the same key",
            async flow =>
            {
                var key = await flow.IssueAsync(flow.World.Member.Session);
                var file = await flow.AttachedAsync(flow.World.Member.Session, key);
                Assert.That(await flow.UmbraIssueAsync(), Is.EqualTo(key), "both companies hold an issue under this key");
                return (flow.World.Outsider.Session, key, file.Id);
            });
        yield return Address(
            "a Member with no grant on the project",
            async flow =>
            {
                var key = await flow.IssueAsync(flow.World.Member.Session);
                var file = await flow.AttachedAsync(flow.World.Member.Session, key);
                return (flow.World.NoGrant.Session, key, file.Id);
            });
        yield return Address(
            "under another issue's key",
            async flow =>
            {
                var key = await flow.IssueAsync(flow.World.Member.Session);
                var other = await flow.IssueAsync(flow.World.Member.Session);
                var file = await flow.AttachedAsync(flow.World.Member.Session, key);
                return (flow.World.Member.Session, other, file.Id);
            });
        yield return Address(
            "a draft nothing has claimed",
            async flow =>
            {
                var key = await flow.IssueAsync(flow.World.Member.Session);
                var draft = await flow.DraftAsync(flow.World.Member.Session);
                return (flow.World.Member.Session, key, draft.Id);
            });
        yield return Address(
            "a deleted issue",
            async flow =>
            {
                var key = await flow.IssueAsync(flow.World.Member.Session);
                var file = await flow.AttachedAsync(flow.World.Member.Session, key);
                await flow.DeleteIssueAsync(key);
                return (flow.World.Member.Session, key, file.Id);
            });
    }

    public static IEnumerable<TestCaseData> ForeignFiles()
    {
        yield return Foreign("another company's draft", async flow => (flow.World.UmbraCompany, await flow.UmbraDraftAsync()));
        yield return Foreign("another company's attached file", async flow => (flow.World.UmbraCompany, await flow.UmbraFileAsync()));
        yield return Foreign(
            "an ungranted project's draft",
            async flow => (flow.World.Company, (await flow.DraftInAsync(flow.World.Member.Session, flow.World.OtherProject)).Id));
        yield return Foreign("an ungranted project's attached file", async flow => (flow.World.Company, await flow.OtherProjectFileAsync()));
    }

    private static TestCaseData Address(string name, Func<MediaFlow, Task<(string Token, string Key, Guid FileId)>> arrange) =>
        new TestCaseData(arrange).SetArgDisplayNames(name);

    private static TestCaseData Foreign(string name, Func<MediaFlow, Task<(Guid CompanyId, Guid FileId)>> arrange) =>
        new TestCaseData(arrange).SetArgDisplayNames(name);
}
