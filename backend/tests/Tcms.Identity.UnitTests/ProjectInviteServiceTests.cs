using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Identity.Persistence;
using PersistedRole = Tcms.Identity.Persistence.Role;
using WireRole = Tcms.Http.Contract.Role;
using WireRoleAssignment = Tcms.Http.Contract.RoleAssignment;

namespace Tcms.Identity.UnitTests;

/// <summary>
/// Plan 034's project invitation as far as it goes without a database: a malformed payload is answered before anything is
/// read, and the view refuses a grant it cannot describe. The writes are <c>ProjectInvitationTests</c>' in the integration
/// suite.
/// </summary>
[TestFixture]
public sealed class ProjectInviteServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid Company = Guid.Parse("01938a00-0000-7000-8000-0000000000d1");
    private static readonly Guid Person = Guid.Parse("01938a00-0000-7000-8000-0000000000d2");
    private static readonly Guid Project = Guid.Parse("01938a00-0000-7000-8000-0000000000d3");
    private static readonly Guid Caller = Guid.Parse("01938a00-0000-7000-8000-0000000000d4");

    [Test]
    public async Task Should_RefuseOnEveryBadField_When_TheInvitationIsMalformed()
    {
        var outcome = await InviteAsync(new ProjectInvitationInput(" ", "nobody"));

        Assert.That((outcome as ProjectInvite.Invalid)?.Errors.Keys, Is.EquivalentTo(new[] { "email", "displayName" }));
    }

    [Test]
    public async Task Should_TraceTheProjectAndTheOutcome_When_AnInvitationIsHandled()
    {
        var spans = new List<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == "Tcms.Identity",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = activity =>
            {
                if (activity.OperationName == IdentityTelemetry.ProjectInviteSpan)
                {
                    spans.Add(activity);
                }
            },
        };
        ActivitySource.AddActivityListener(listener);

        await InviteAsync(new ProjectInvitationInput(" ", "nobody"));

        Assert.Multiple(() =>
        {
            Assert.That(spans.Select(span => span.GetTagItem(TelemetryAttributes.ProjectId)), Is.EqualTo(new object[] { Project }));
            Assert.That(spans.Select(span => span.GetTagItem(TelemetryAttributes.Outcome)), Is.EqualTo(new object[] { "invalid" }));
        });
    }

    [TestCase(false, true)]
    [TestCase(true, false)]
    public void Should_RefuseTheView_When_TheGrantCannotBeDescribed(bool named, bool withUser)
    {
        var grant = new WireRoleAssignment(
            Now,
            null,
            Person,
            Project,
            named ? "Alpha" : null,
            new WireRole(true, true, "Does a project's work.", PersistedRole.MemberId, RoleName.Member, [], Tcms.Http.Contract.RoleScope.PROJECT),
            null,
            withUser ? new UserRef(null, "Sam Lee", "sam@example.test", Person) : null);

        Assert.That(
            () => ProjectInviteService.ViewOf(grant, CompanyMembership.Invite(Company, Person, "Sam Lee", null, Now)),
            Throws.InvalidOperationException);
    }

    private static async Task<ProjectInvite> InviteAsync(ProjectInvitationInput input)
    {
        await using var provider = IdentityServices.Build();
        await using var scope = provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ProjectInviteService>()
            .InviteAsync(Caller, Project, input, CancellationToken.None);
    }
}
