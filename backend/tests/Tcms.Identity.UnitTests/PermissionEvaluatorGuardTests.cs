using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy;

namespace Tcms.Identity.UnitTests;

/// <summary>
/// The evaluator's refusals, which are decided before any SQL runs — over a connection string nothing opens. What it
/// answers is <c>PermissionEvaluatorTests</c>', against Postgres.
/// </summary>
[TestFixture]
public sealed class PermissionEvaluatorGuardTests
{
    private static readonly Guid User = new("0000b200-0000-0000-0000-00000000ab01");
    private static readonly Guid Company = new("0000b200-0000-0000-0000-00000000ac01");

    [Test]
    public async Task Should_NameTheCompanyWideQuestion_When_TheProjectIdIsEmpty()
    {
        await using var provider = IdentityServices.Build();
        await using var scope = provider.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(Company);
        var evaluator = scope.ServiceProvider.GetRequiredService<IPermissionEvaluator>();

        Assert.Multiple(() =>
        {
            Assert.That(() => evaluator.EvaluateAsync(User, Guid.Empty, CancellationToken.None),
                Throws.ArgumentException.With.Message.Contains("EvaluateCompanyWide"));
            Assert.That(() => evaluator.QualifierOfAsync(User, Guid.Empty, "case:read", CancellationToken.None),
                Throws.ArgumentException.With.Message.Contains("project-scoped"));
        });
    }

    [Test]
    public async Task Should_RequireACompany_When_AskedInTheInstanceScope()
    {
        await using var provider = IdentityServices.Build();
        await using var scope = provider.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterInstance();
        var evaluator = scope.ServiceProvider.GetRequiredService<IPermissionEvaluator>();

        Assert.Multiple(() =>
        {
            Assert.That(() => evaluator.EvaluateAsync(User, Company, CancellationToken.None), Throws.TypeOf<CompanyContextMissingException>());
            Assert.That(() => evaluator.EvaluateCompanyWideAsync(User, CancellationToken.None), Throws.TypeOf<CompanyContextMissingException>());
        });
    }

    [Test]
    public async Task Should_DoNothing_When_ThereIsNoMemoToForget()
    {
        await using var provider = IdentityServices.Build();
        await using var scope = provider.CreateAsyncScope();

        Assert.That(() => scope.ServiceProvider.GetRequiredService<IPermissionEvaluator>().ForgetMemoizedAnswers(), Throws.Nothing);
    }
}
