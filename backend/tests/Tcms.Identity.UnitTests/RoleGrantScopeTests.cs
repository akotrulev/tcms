using Tcms.Identity.Persistence;

namespace Tcms.Identity.UnitTests;

/// <summary>Which role may land at which scope: SYSTEM never here, COMPANY never on one project, PROJECT anywhere.</summary>
[TestFixture]
public sealed class RoleGrantScopeTests
{
    private static readonly Guid Project = Guid.Parse("01938a00-0000-7000-8000-0000000000aa");

    [TestCase(RoleScope.System, false, "Instance-wide roles are granted by the operator, not from here.")]
    [TestCase(RoleScope.System, true, "Instance-wide roles are granted by the operator, not from here.")]
    [TestCase(RoleScope.Company, true, "This role applies to the whole company, so it cannot be granted on a single project.")]
    public void Should_RefuseTheRole_When_ItsScopeDoesNotFit(string scope, bool onProject, string error)
    {
        Assert.That(RoleGrantService.ScopeError(scope, onProject ? Project : null), Is.EqualTo(error));
    }

    [TestCase(RoleScope.Company, false)]
    [TestCase(RoleScope.Project, false)]
    [TestCase(RoleScope.Project, true)]
    public void Should_AllowTheRole_When_ItsScopeFits(string scope, bool onProject)
    {
        Assert.That(RoleGrantService.ScopeError(scope, onProject ? Project : null), Is.Null);
    }
}
