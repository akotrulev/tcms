namespace Tcms.IntegrationTests.Acceptance.Media;

/// <summary>The two people to whom nothing of Media exists (plan 035 AC18).</summary>
public static class StrangerRows
{
    public static IEnumerable<TestCaseData> CannotSeeMedia()
    {
        yield return Row("a Member with no grant on the project", world => world.NoGrant);
        yield return Row("another company's Member", world => world.Outsider);
    }

    private static TestCaseData Row(string name, Func<MediaWorld, MediaPerson> who) => new TestCaseData(who).SetArgDisplayNames(name);
}
