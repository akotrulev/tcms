using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Tcms.Storage;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Provisioning.UnitTests;

/// <summary>
/// The refusals no verb run reaches (plan 026 D21), from the Java <c>ExportCompanyTest</c>: a walk outside the company's
/// context reads zero rows from every policed table and produces an archive that opens fine and is empty.
/// </summary>
[TestFixture]
public sealed class ExportCompanyServiceTests
{
    private static readonly Company Alpha = Company.Provision(
        new Guid("7d000000-0000-4000-8000-000000000001"), "alpha", "Alpha & Sons", new(2026, 12, 17, 8, 0, 0, TimeSpan.Zero));

    private static readonly Guid BetaId = new("7d000000-0000-4000-8000-000000000002");

    private static string NeverWritten => Path.Combine(TestContext.CurrentContext.WorkDirectory, "never", "written.zip");

    [Test]
    public async Task Should_RefuseAndLeaveNoFile_When_NoCompanyContextIsOpen()
    {
        await using var provider = Build();
        await using var scope = provider.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<ExportCompanyService>();

        Assert.ThrowsAsync<CompanyContextMissingException>(() => service.ExportAsync(Alpha, NeverWritten, CancellationToken.None));
        Assert.That(Directory.Exists(Path.GetDirectoryName(NeverWritten)), Is.False);
    }

    [Test]
    public async Task Should_RefuseAndLeaveNoFile_When_TheContextNamesAnotherCompany()
    {
        await using var provider = Build();
        await using var scope = provider.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(BetaId);
        var service = scope.ServiceProvider.GetRequiredService<ExportCompanyService>();

        var refusal = Assert.ThrowsAsync<ExportRefusedException>(() => service.ExportAsync(Alpha, NeverWritten, CancellationToken.None));

        Assert.Multiple(() =>
        {
            Assert.That(refusal?.Message, Does.Contain($"is {BetaId} but the export was asked for {Alpha.Id}"));
            Assert.That(Directory.Exists(Path.GetDirectoryName(NeverWritten)), Is.False);
        });
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("7d000000-0000-4000-8000-000000000002")]
    public void Should_RefuseTheWalk_When_TheSessionIsNotSetToTheCompany(string? current)
    {
        Assert.That(() => ExportCompanyService.RequireCompany(current, Alpha.Id, "at the end of the walk"),
            Throws.TypeOf<ExportRefusedException>().With.Message.StartsWith($"app.current_company is '{current}' at the end of the walk"));
    }

    [Test]
    public void Should_LetTheWalkGoOn_When_TheSessionIsSetToTheCompany()
    {
        Assert.That(() => ExportCompanyService.RequireCompany(Alpha.Id.ToString(), Alpha.Id, "at the start of the walk"), Throws.Nothing);
    }

    [Test]
    public void Should_NameTheCompany_When_TheReadmeIsWritten()
    {
        Assert.That(ExportCompanyService.ReadmeOf(Alpha), Does.StartWith("TCMS company export — Alpha & Sons (alpha)\n\ntables/ "));
    }

    /// <summary>The stores probe their directories when built, so they are substituted: these refusals come first.</summary>
    private static ServiceProvider Build() => ProvisioningServices.Build(customize: services =>
    {
        services.AddSingleton(Substitute.For<IAttachmentStore>());
        services.AddSingleton(Substitute.For<IReportStore>());
        services.AddSingleton(Substitute.For<IRawReportStore>());
        services.AddSingleton(Substitute.For<IBlobInventory>());
    });
}
