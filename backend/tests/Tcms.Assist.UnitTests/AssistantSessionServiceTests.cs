using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Tcms.Http.Contract;
using Tcms.Identity;
using Tcms.Project;
using Tcms.Tenancy;

namespace Tcms.Assist.UnitTests;

/// <summary>Who gets an in-app credential, and for what.</summary>
[TestFixture]
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public sealed class AssistantSessionServiceTests
{
    private static readonly Guid User = Guid.Parse("e3900000-0000-4000-8000-000000000001");
    private static readonly Guid Company = Guid.Parse("e3900000-0000-4000-8000-0000000000c0");
    private static readonly Guid Project = Guid.Parse("e3900000-0000-4000-8000-0000000000e0");
    private static readonly Guid Row = Guid.Parse("e3900000-0000-4000-8000-0000000000d0");

    private static readonly AssistantCredential Credential = new(new DateTimeOffset(2026, 12, 21, 9, 15, 0, TimeSpan.Zero), "a.b.c");

    private readonly IProjectAccess access = Substitute.For<IProjectAccess>();
    private readonly IAiTokens tokens = Substitute.For<IAiTokens>();
    private readonly IAssistantCredentials credentials = Substitute.For<IAssistantCredentials>();
    private readonly ICompanyContext company = Substitute.For<ICompanyContext>();

    public AssistantSessionServiceTests()
    {
        company.CompanyId.Returns(Company);
        tokens.InAppAsync(User, Arg.Any<Guid?>(), Arg.Any<CancellationToken>()).Returns(Row);
        credentials.Issue(User, Company, Row).Returns(Credential);
    }

    private AssistantSessionService Service =>
        new(access, tokens, credentials, company, NullLogger<AssistantSessionService>.Instance);

    [Test]
    public async Task Should_IssueForTheRow_When_NoProjectIsAsked() =>
        Assert.That(await Service.OpenAsync(User, null, CancellationToken.None), Is.SameAs(Credential));

    [Test]
    public async Task Should_IssueForTheRow_When_TheProjectIsReadable()
    {
        access.CanViewAsync(User, Project, Arg.Any<CancellationToken>()).Returns(true);

        Assert.That(await Service.OpenAsync(User, Project, CancellationToken.None), Is.SameAs(Credential));
    }

    [Test]
    public async Task Should_IssueNothing_When_TheProjectIsNotReadable() =>
        Assert.That(await Service.OpenAsync(User, Project, CancellationToken.None), Is.Null);

    [Test]
    public async Task Should_IssueNothing_When_TheSessionHasNoCompany()
    {
        company.CompanyId.Returns((Guid?)null);

        Assert.That(await Service.OpenAsync(User, null, CancellationToken.None), Is.Null);
    }
}
