namespace Tcms.IntegrationTests.Acceptance.Media;

/// <summary>Files <c>Member</c> may not claim in Media, each with how to make one (plan 035 TP-014, TP-015).</summary>
public static class ForeignFileRows
{
    public static IEnumerable<TestCaseData> NotTheCallersDraft()
    {
        yield return Row("another member's draft", async flow => (await flow.DraftAsync(flow.World.Colleague.Session)).Id);
        yield return Row(
            "the caller's draft in another project",
            async flow => (await flow.DraftInAsync(flow.World.Member.Session, flow.World.OtherProject)).Id);
        yield return Row(
            "a file already on another issue",
            async flow =>
            {
                var elsewhere = await flow.IssueAsync(flow.World.Member.Session);
                return (await flow.AttachedAsync(flow.World.Member.Session, elsewhere)).Id;
            });
        yield return Row("an id nothing holds", _ => Task.FromResult(Guid.Parse("0193c000-0000-7000-8000-000000000035")));
    }

    private static TestCaseData Row(string name, Func<MediaFlow, Task<Guid>> arrange) =>
        new TestCaseData(arrange).SetArgDisplayNames(name);
}
