namespace Tcms.Provisioning.UnitTests;

/// <summary>
/// <c>provision-company</c>'s arguments and report. The argument cases are the Java <c>ProvisionCompanyCommandTest</c>'s:
/// every one lands in a field that never changes afterwards.
/// </summary>
[TestFixture]
public sealed class ProvisionCompanyCommandTests
{
    private const string Link = "http://localhost:5173/accept-invitation?token=secret";

    private static readonly string[] Minimum =
        ["--slug=acme", "--name=Acme Corporation", "--admin-email=ops@acme.test", "--admin-name=A. Kotrulev"];

    private static readonly DateTimeOffset Expiry = new(2026, 12, 24, 9, 30, 0, TimeSpan.Zero);

    private static readonly ProvisionCompanyResult Fresh = new(
        new Guid("7d000000-0000-4000-8000-000000000001"),
        true,
        new Guid("7d000000-0000-4000-8000-000000000002"),
        true,
        true,
        true,
        1,
        new Guid("7d000000-0000-4000-8000-000000000003"),
        true,
        Link,
        Expiry);

    private static readonly ProvisionCompanyResult Rerun = Fresh with
    {
        CompanyCreated = false,
        AdminUserCreated = false,
        MembershipCreated = false,
        AdminGrantCreated = false,
        BaselineGrantsCreated = 0,
        ProjectCreated = false,
        InvitationLink = null,
    };

    private static IEnumerable<TestCaseData> OneChangeEach()
    {
        yield return new TestCaseData(Rerun with { CompanyCreated = true }).SetArgDisplayNames("company");
        yield return new TestCaseData(Rerun with { AdminUserCreated = true }).SetArgDisplayNames("admin account");
        yield return new TestCaseData(Rerun with { MembershipCreated = true }).SetArgDisplayNames("membership");
        yield return new TestCaseData(Rerun with { AdminGrantCreated = true }).SetArgDisplayNames("admin grant");
        yield return new TestCaseData(Rerun with { BaselineGrantsCreated = 3 }).SetArgDisplayNames("baseline repaired");
        yield return new TestCaseData(Rerun with { ProjectCreated = true }).SetArgDisplayNames("project");
        yield return new TestCaseData(Rerun with { InvitationLink = Link }).SetArgDisplayNames("lapsed link replaced");
    }

    [Test]
    public void Should_ParseTheMinimumSet_When_NoFirstProjectIsAsked()
    {
        var request = ProvisionCompanyCommand.Parse(new OperatorOptions(Minimum));

        Assert.Multiple(() =>
        {
            Assert.That(request.Slug, Is.EqualTo("acme"));
            Assert.That(request.DisplayName, Is.EqualTo("Acme Corporation"));
            Assert.That(request.AdminEmail, Is.EqualTo("ops@acme.test"));
            Assert.That(request.AdminName, Is.EqualTo("A. Kotrulev"));
            Assert.That(request.FirstProject, Is.Null);
        });
    }

    [Test]
    public void Should_ParseAFirstProject_When_BothOfItsArgumentsAreGiven()
    {
        var request = ProvisionCompanyCommand.Parse(
            new OperatorOptions([.. Minimum, "--project-key=OLB", "--project-name=Acme Online Banking"]));

        Assert.That((request.FirstProject?.Key, request.FirstProject?.Name), Is.EqualTo(("OLB", "Acme Online Banking")));
    }

    [TestCase("--project-key=OLB")]
    [TestCase("--project-name=Online Banking")]
    public void Should_RefuseHalfAProject_When_OnlyOneOfItsArgumentsIsGiven(string half)
    {
        Assert.That(() => ProvisionCompanyCommand.Parse(new OperatorOptions([.. Minimum, half])),
            Throws.TypeOf<OperatorUsageException>().With.Message.Contains("go together"));
    }

    [TestCase("slug")]
    [TestCase("name")]
    [TestCase("admin-email")]
    [TestCase("admin-name")]
    public void Should_NameTheMissingArgument_When_ARequiredOneIsAbsent(string option)
    {
        var without = Minimum.Where(argument => !argument.StartsWith($"--{option}=", StringComparison.Ordinal)).ToList();

        Assert.That(() => ProvisionCompanyCommand.Parse(new OperatorOptions(without)),
            Throws.TypeOf<OperatorUsageException>().With.Message.EqualTo($"Missing required argument --{option}"));
    }

    [Test]
    public void Should_ReportEveryPartAndTheLink_When_TheCompanyIsNew()
    {
        Assert.That(ProvisionCompanyCommand.Report(Fresh), Is.EqualTo(new[]
        {
            "Company id: 7d000000-0000-4000-8000-000000000001",
            "Admin user id: 7d000000-0000-4000-8000-000000000002",
            "Project id: 7d000000-0000-4000-8000-000000000003",
            "  created company",
            "  created admin account",
            "  created company membership (invited)",
            "  created Company Admin grant",
            "  created first project",
            "  granted the company:read baseline to 1 member(s)",
            "",
            "The administrator is INVITED, not active: they hold no permission until they accept and set a password.",
            "Give them this link — it is single-use and expires 2026-12-24T09:30:00Z:",
            "",
            $"  {Link}",
        }));
    }

    [Test]
    public void Should_SayNothingWasCreatedAndTheOldLinkStands_When_TheRunChangedNothing()
    {
        var report = ProvisionCompanyCommand.Report(Rerun with { ProjectId = null });

        Assert.Multiple(() =>
        {
            Assert.That(report, Has.Member("  existed company"));
            Assert.That(report, Has.None.Contains("project"), "no project was asked for, so none is reported");
            Assert.That(report, Has.Some.StartsWith("Nothing was created — this company was already provisioned."));
            Assert.That(report, Has.Some.StartsWith("An invitation is already outstanding and was NOT replaced"));
            Assert.That(report, Has.Some.Contains("It expires 2026-12-24T09:30:00Z;"));
        });
    }

    [Test]
    public void Should_SayTheyHaveAccepted_When_NoInvitationIsOutstanding()
    {
        var report = ProvisionCompanyCommand.Report(Rerun with { InvitationExpiry = null });

        Assert.That(report[^1], Is.EqualTo(
            "The administrator has already accepted; no invitation was issued. They sign in with their existing password."));
    }

    [TestCaseSource(nameof(OneChangeEach))]
    public void Should_NotCallTheRunANoOp_When_AnyPartChanged(object result)
    {
        Assert.That(ProvisionCompanyCommand.Report((ProvisionCompanyResult)result), Has.None.StartsWith("Nothing was created"));
    }
}
