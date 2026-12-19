using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Identity.UnitTests;

/// <summary>
/// How <c>IdentityProjectAccess</c> turns the evaluator's qualifier into a row decision — the Java's two switches —
/// over a substitute <see cref="IPermissionEvaluator"/>. The evaluator itself is proven against Postgres by
/// <c>PermissionEvaluatorTests</c>.
/// </summary>
[TestFixture]
public sealed class IdentityProjectAccessTests
{
    private static readonly Guid Caller = new("0000b200-0000-0000-0000-00000000aa01");
    private static readonly Guid Someone = new("0000b200-0000-0000-0000-00000000aa02");
    private static readonly Guid OnProject = new("0000b200-0000-0000-0000-00000000ff01");

    private ServiceProvider? provider;
    private AsyncServiceScope scope;
    private IPermissionEvaluator evaluator = Substitute.For<IPermissionEvaluator>();

    [SetUp]
    public void OpenAScope()
    {
        provider = IdentityServices.Build();
        scope = provider.CreateAsyncScope();
        evaluator = Substitute.For<IPermissionEvaluator>();
    }

    [TearDown]
    public async Task CloseTheScope()
    {
        await scope.DisposeAsync();
        if (provider is not null)
        {
            await provider.DisposeAsync();
        }
    }

    private IdentityProjectAccess Access() =>
        new(evaluator, scope.ServiceProvider.GetRequiredService<TcmsDbContext>(), scope.ServiceProvider.GetRequiredService<CompanyContext>());

    private void Qualified(PermissionQualifier qualifier) =>
        evaluator.QualifierOfAsync(Caller, OnProject, "case:delete", Arg.Any<CancellationToken>()).Returns(qualifier);

    [TestCase(PermissionQualifier.All, true)]
    [TestCase(PermissionQualifier.Own, true)]
    [TestCase(PermissionQualifier.None, false)]
    public async Task Should_DecideByQualifier_When_TheCallerAuthoredTheRow(PermissionQualifier qualifier, bool expected)
    {
        Qualified(qualifier);

        Assert.That(await Access().CanDoOnAuthoredAsync(Caller, OnProject, "case:delete", Caller, CancellationToken.None), Is.EqualTo(expected));
    }

    [TestCase(PermissionQualifier.All, true)]
    [TestCase(PermissionQualifier.Own, false)]
    public async Task Should_DecideByQualifier_When_SomeoneElseAuthoredTheRow(PermissionQualifier qualifier, bool expected)
    {
        Qualified(qualifier);

        Assert.That(await Access().CanDoOnAuthoredAsync(Caller, OnProject, "case:delete", Someone, CancellationToken.None), Is.EqualTo(expected));
    }

    [Test]
    public void Should_Refuse_When_AuthorshipIsAskedOfAPlanScopedPermission()
    {
        Qualified(PermissionQualifier.PlanScope);

        Assert.That(() => Access().CanDoOnAuthoredAsync(Caller, OnProject, "case:delete", Caller, CancellationToken.None),
            Throws.InvalidOperationException.With.Message.Contains("CanDoOnScopeAsync"));
    }

    [TestCase(PermissionQualifier.All, false, true)]
    [TestCase(PermissionQualifier.PlanScope, true, true)]
    [TestCase(PermissionQualifier.PlanScope, false, false)]
    [TestCase(PermissionQualifier.None, true, false)]
    public async Task Should_DecideByQualifier_When_RowScopeIsAsked(PermissionQualifier qualifier, bool planScoped, bool expected)
    {
        Qualified(qualifier);

        Assert.That(await Access().CanDoOnScopeAsync(Caller, OnProject, "case:delete", planScoped, CancellationToken.None), Is.EqualTo(expected));
    }

    [Test]
    public void Should_Refuse_When_RowScopeIsAskedOfAnOwnQualifiedPermission()
    {
        Qualified(PermissionQualifier.Own);

        Assert.That(() => Access().CanDoOnScopeAsync(Caller, OnProject, "case:delete", true, CancellationToken.None),
            Throws.InvalidOperationException.With.Message.Contains("CanDoOnAuthoredAsync"));
    }

    [Test]
    public async Task Should_AskTheProjectTerm_When_ViewingAProject()
    {
        var held = PermissionSet.Of(PermissionCatalogue.Default,
            new Dictionary<string, PermissionQualifier> { ["project:read"] = PermissionQualifier.All });
        evaluator.EvaluateAsync(Caller, OnProject, Arg.Any<CancellationToken>()).Returns(held);

        var canView = await Access().CanViewAsync(Caller, OnProject, CancellationToken.None);

        Assert.That(canView, Is.True);
    }

    [Test]
    public async Task Should_AskTheCompanyTerm_When_AskedInTheCompany()
    {
        var held = PermissionSet.Of(PermissionCatalogue.Default,
            new Dictionary<string, PermissionQualifier> { ["project:read"] = PermissionQualifier.All });
        evaluator.EvaluateCompanyWideAsync(Caller, Arg.Any<CancellationToken>()).Returns(held);

        var canCreate = await Access().CanDoInCompanyAsync(Caller, "project:create", CancellationToken.None);

        Assert.That(canCreate, Is.False, "project:read on the company term is not project:create");
    }

    [Test]
    public void Should_Throw_When_RoleNamesAreAskedWithNoCompany()
    {
        Assert.That(() => Access().EffectiveProjectRoleNamesAsync(Caller, [OnProject], CancellationToken.None),
            Throws.TypeOf<CompanyContextMissingException>());
    }
}
