using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Tenancy;

namespace Tcms.Identity.UnitTests;

/// <summary><c>RequirePermission</c>: which question the filter asks, and what a refusal says.</summary>
[TestFixture]
public sealed class PermissionEndpointFilterTests
{
    private static readonly Guid User = new("0000b300-0000-0000-0000-0000000000a1");
    private static readonly Guid Company = new("0000b300-0000-0000-0000-0000000000c1");
    private static readonly Guid ProjectId = new("0000b300-0000-0000-0000-0000000000f1");
    private static readonly object Passed = new();

    private IPermissionEvaluator evaluator = null!;
    private ICompanyContext companyContext = null!;

    [SetUp]
    public void Substitutes()
    {
        evaluator = Substitute.For<IPermissionEvaluator>();
        companyContext = Substitute.For<ICompanyContext>();
    }

    [Test]
    public async Task Should_AskInstanceWide_When_NoCompanyIsOpen()
    {
        evaluator.EvaluateInstanceWideAsync(User, Arg.Any<CancellationToken>()).Returns(Held("instance:audit"));

        Assert.That(await InvokeAsync("instance:audit", null), Is.SameAs(Passed));
    }

    [Test]
    public async Task Should_RefuseAtSystemScope_When_TheInstanceGrantIsMissing()
    {
        evaluator.EvaluateInstanceWideAsync(User, Arg.Any<CancellationToken>()).Returns(Held());

        var refused = (ProblemResult)(await InvokeAsync("instance:audit", null))!;

        Assert.That(refused.Problem, Is.EqualTo(Problem(
            "This needs the instance:audit permission on this instance, which you do not hold.", "instance:audit", ProblemScope.SYSTEM)));
    }

    [Test]
    public async Task Should_AskCompanyWide_When_TheRouteNamesNoProject()
    {
        companyContext.CompanyId.Returns(Company);
        evaluator.EvaluateCompanyWideAsync(User, Arg.Any<CancellationToken>()).Returns(Held());

        var refused = (ProblemResult)(await InvokeAsync("company:members", null))!;

        Assert.That(refused.Problem.Scope, Is.EqualTo(ProblemScope.COMPANY));
    }

    [Test]
    public async Task Should_Pass_When_TheProjectGrantHoldsThePermission()
    {
        companyContext.CompanyId.Returns(Company);
        evaluator.EvaluateAsync(User, ProjectId, Arg.Any<CancellationToken>()).Returns(Held("project:read", "project:contribute"));

        Assert.That(await InvokeAsync("project:contribute", ProjectId.ToString()), Is.SameAs(Passed));
    }

    [Test]
    public async Task Should_AnswerNotFound_When_TheCallerCannotReadTheProject()
    {
        companyContext.CompanyId.Returns(Company);
        evaluator.EvaluateAsync(User, ProjectId, Arg.Any<CancellationToken>()).Returns(Held());

        Assert.That(await InvokeAsync("project:contribute", ProjectId.ToString()), Is.TypeOf<NotFound>());
    }

    [Test]
    public async Task Should_RefuseAtProjectScope_When_TheProjectIsReadableButThePermissionIsMissing()
    {
        companyContext.CompanyId.Returns(Company);
        evaluator.EvaluateAsync(User, ProjectId, Arg.Any<CancellationToken>()).Returns(Held("project:read"));

        var refused = (ProblemResult)(await InvokeAsync("project:contribute", ProjectId.ToString()))!;

        Assert.That(refused.Problem.Scope, Is.EqualTo(ProblemScope.PROJECT));
    }

    [Test]
    public async Task Should_AskCompanyWide_When_TheProjectRouteValueIsNotAnId()
    {
        companyContext.CompanyId.Returns(Company);
        evaluator.EvaluateCompanyWideAsync(User, Arg.Any<CancellationToken>()).Returns(Held("project:contribute"));

        Assert.That(await InvokeAsync("project:contribute", "not-an-id"), Is.SameAs(Passed));
    }

    [Test]
    public void Should_RefuseToMap_When_ThePermissionIsNotInTheCatalogue()
    {
        var builder = Substitute.For<IEndpointConventionBuilder>();

        Assert.That(() => builder.RequirePermission("case:obliterate"), Throws.ArgumentException.With.Message.Contains("case:obliterate"));
    }

    private static PermissionSet Held(params string[] keys) =>
        PermissionSet.Of(PermissionCatalogue.Default, keys.ToDictionary(key => key, _ => PermissionQualifier.All, StringComparer.Ordinal));

    private static Problem Problem(string detail, string permission, ProblemScope scope) =>
        new(detail, null, null, permission, scope, 403, "Not allowed", "about:blank");

    private async Task<object?> InvokeAsync(string permission, string? projectRouteValue)
    {
        var services = new ServiceCollection().AddSingleton(evaluator).AddSingleton(companyContext).BuildServiceProvider();
        var http = new DefaultHttpContext
        {
            RequestServices = services,
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(TcmsClaims.Subject, User.ToString())], "test")),
        };
        if (projectRouteValue is not null)
        {
            http.Request.RouteValues[PermissionEndpointFilter.ProjectRouteValue] = projectRouteValue;
        }

        return await new PermissionEndpointFilter(permission).InvokeAsync(
            new DefaultEndpointFilterInvocationContext(http), _ => ValueTask.FromResult<object?>(Passed));
    }
}
