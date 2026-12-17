using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Project;
using Tcms.Repository.Suites;
using Tcms.Tenancy.Persistence;

namespace Tcms.Repository.UnitTests;

/// <summary><c>AddTcmsRepository()</c> adds the nineteen <c>repository</c> tables of plan 027 §1 to <c>TcmsDbContext</c>'s model and the two subjects to the port.</summary>
[TestFixture]
public sealed class RepositoryRegistrationTests
{
    [Test]
    public async Task Should_MapTheRepositoryTables_When_TheModuleIsRegistered()
    {
        await using var provider = RepositoryServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var tables = scope.ServiceProvider.GetRequiredService<TcmsDbContext>().Model.GetEntityTypes()
            .Where(entity => entity.ClrType.Assembly == typeof(RepositoryServiceCollectionExtensions).Assembly)
            .Select(entity => entity.GetTableName());

        Assert.That(tables, Is.EquivalentTo(new[]
        {
            "ai_proposal", "case_automation_tag", "case_classification", "case_condition", "case_condition_optout",
            "case_doc_link", "case_flake", "case_health", "case_tag", "condition", "suite", "suite_case",
            "suite_condition", "suite_tag_rule", "suite_version", "test_case", "test_case_draft", "test_case_version",
            "test_step",
        }));
    }

    [Test]
    public async Task Should_ResolveOneDirectoryForACaseAndOneForASuite_When_TheModuleIsRegistered()
    {
        await using var provider = RepositoryServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var directories = scope.ServiceProvider.GetServices<IReviewSubjectDirectory>().ToList();

        Assert.Multiple(() =>
        {
            Assert.That(directories.Select(directory => directory.SubjectType), Is.EquivalentTo(new[] { ReviewSubjectType.Case, ReviewSubjectType.Suite }));
            Assert.That(directories.Select(directory => directory.GetType()), Is.EquivalentTo(new[] { typeof(CaseReviewSubjects), typeof(SuiteReviewSubjects) }));
        });
    }

    [Test]
    public void Should_KeepOneDirectoryPerSubject_When_TheModuleIsRegisteredTwice()
    {
        var services = new ServiceCollection();
        services.AddTcmsRepository();
        services.AddTcmsRepository();

        Assert.That(
            services.Count(descriptor => descriptor.ServiceType == typeof(IReviewSubjectDirectory)),
            Is.EqualTo(2));
    }

    [Test]
    public async Task Should_ResolveTheSuiteServicesAndOneSharedMembershipPerScope_When_TheModuleIsRegistered()
    {
        await using var provider = RepositoryServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var write = scope.ServiceProvider.GetRequiredService<SuiteWriteService>();
        var status = scope.ServiceProvider.GetRequiredService<SuiteStatusService>();
        var versions = scope.ServiceProvider.GetRequiredService<SuiteVersions>();

        Assert.Multiple(() =>
        {
            Assert.That(write, Is.Not.Null);
            Assert.That(status, Is.Not.Null);
            Assert.That(versions, Is.SameAs(scope.ServiceProvider.GetRequiredService<SuiteVersions>()));
        });
    }

    [Test]
    public async Task Should_ResolveTheLifecycleAttachmentAndProposalServices_When_TheModuleIsRegistered()
    {
        await using var provider = RepositoryServices.Build();
        await using var scope = provider.CreateAsyncScope();

        object[] resolved =
        [
            scope.ServiceProvider.GetRequiredService<Tcms.Repository.Lifecycle.CaseQuarantineService>(),
            scope.ServiceProvider.GetRequiredService<Tcms.Repository.Lifecycle.CaseDraftService>(),
            scope.ServiceProvider.GetRequiredService<Tcms.Repository.Lifecycle.CaseCloneService>(),
            scope.ServiceProvider.GetRequiredService<Tcms.Repository.Attachments.CaseAttachmentService>(),
            scope.ServiceProvider.GetRequiredService<Tcms.Repository.Proposals.AiProposalService>(),
            scope.ServiceProvider.GetRequiredService<Tcms.Repository.Proposals.AiProposalDecisionService>(),
        ];

        Assert.That(resolved, Has.All.Not.Null);
    }
}
