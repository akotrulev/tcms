namespace Tcms.IntegrationTests.Acceptance.Media;

/// <summary>Who uploads and who removes, cell by cell (plan 035 TP-017): the two tokens of each row.</summary>
public static class FileRemovalRows
{
    public static IEnumerable<TestCaseData> Allowed()
    {
        yield return Row("the uploader, a Member", flow => Pair(flow.World.Member.Session, flow.World.Member.Session));
        yield return Row("a Manager, of a Member's file", flow => Pair(flow.World.Member.Session, flow.World.Manager.Session));
        yield return Row("a Company Admin, of a Member's file", flow => Pair(flow.World.Member.Session, flow.World.CompanyAdmin.Session));
        yield return Row(
            "an assistant, of its own file",
            async flow =>
            {
                var assistant = await flow.AssistantAsync(flow.World.Member);
                return (assistant, assistant);
            });
    }

    public static IEnumerable<TestCaseData> Refused()
    {
        yield return Row("another Member", flow => Pair(flow.World.Member.Session, flow.World.Colleague.Session));
        yield return Row(
            "a Member's assistant, of another's file",
            async flow => (flow.World.Colleague.Session, await flow.AssistantAsync(flow.World.Member)));
        yield return Row(
            "a Manager's assistant, of a Member's file",
            async flow => (flow.World.Member.Session, await flow.AssistantAsync(flow.World.Manager)));
        yield return Row(
            "a CI credential, of its own file",
            async flow =>
            {
                var credential = await flow.CiCredentialAsync();
                return (credential, credential);
            });
    }

    private static Task<(string Uploader, string Remover)> Pair(string uploader, string remover) => Task.FromResult((uploader, remover));

    private static TestCaseData Row(string name, Func<MediaFlow, Task<(string Uploader, string Remover)>> arrange) =>
        new TestCaseData(arrange).SetArgDisplayNames(name);
}
