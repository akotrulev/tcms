namespace Tcms.IntegrationTests.Acceptance.Media;

/// <summary>Who is refused each storage read (plan 035 TP-034).</summary>
public static class StorageUsageRows
{
    public static IEnumerable<TestCaseData> RefusedTheCompanyRead()
    {
        yield return Row("a Member", world => world.Member);
        yield return Row("a Manager", world => world.Manager);
        yield return Row("a Finance", world => world.Finance);
        yield return Row("an Account Manager", world => world.AccountManager);
    }

    public static IEnumerable<TestCaseData> RefusedTheInstanceRead()
    {
        yield return Row("a Company Admin", world => world.CompanyAdmin);
        foreach (var row in RefusedTheCompanyRead())
        {
            yield return row;
        }
    }

    private static TestCaseData Row(string name, Func<MediaWorld, MediaPerson> who) => new TestCaseData(who).SetArgDisplayNames(name);
}
