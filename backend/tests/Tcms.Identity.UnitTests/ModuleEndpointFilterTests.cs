using System.Diagnostics.Metrics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Tenancy;

namespace Tcms.Identity.UnitTests;

/// <summary><c>RequireModule</c>'s filter: on, off and no company open (plan 050 B2).</summary>
[TestFixture]
public sealed class ModuleEndpointFilterTests
{
    private static readonly Guid Company = new("00050b20-0000-0000-0000-0000000000c1");
    private static readonly object Passed = new();

    private ICompanyContext companyContext = null!;
    private ICompanyModules modules = null!;

    [SetUp]
    public void Substitutes()
    {
        companyContext = Substitute.For<ICompanyContext>();
        companyContext.CompanyId.Returns(Company);
        modules = Substitute.For<ICompanyModules>();
    }

    [Test]
    public async Task Should_Pass_When_TheModuleIsOn()
    {
        modules.IsOnAsync(CompanyModule.Staffing, Arg.Any<CancellationToken>()).Returns(true);

        Assert.That(await InvokeAsync(CompanyModule.Staffing), Is.SameAs(Passed));
    }

    [Test]
    public async Task Should_PassWithoutAskingTheSwitches_When_NoCompanyIsOpen()
    {
        companyContext.CompanyId.Returns((Guid?)null);

        Assert.That(await InvokeAsync(CompanyModule.Time), Is.SameAs(Passed));

        await modules.DidNotReceiveWithAnyArgs().IsOnAsync(default, default);
    }

    [TestCase(CompanyModule.Time, "Time", "time")]
    [TestCase(CompanyModule.Staffing, "Staffing", "staffing")]
    [TestCase(CompanyModule.Clients, "Clients", "clients")]
    [TestCase(CompanyModule.Billing, "Billing", "billing")]
    public async Task Should_RefuseAndCountIt_When_TheModuleIsOff(CompanyModule module, string named, string tag)
    {
        var counted = new List<object?>();
        using var listener = new MeterListener
        {
            InstrumentPublished = (instrument, self) =>
            {
                if (instrument.Name == "tcms.identity.module.refusals")
                {
                    self.EnableMeasurementEvents(instrument);
                }
            },
        };
        listener.SetMeasurementEventCallback<long>((_, _, tags, _) => counted.AddRange(tags.ToArray().Select(found => found.Value)));
        listener.Start();

        var refused = (ProblemResult)(await InvokeAsync(module))!;

        Assert.Multiple(() =>
        {
            Assert.That(refused.Problem, Is.EqualTo(new Problem(
                $"{named} is switched off for this company. A company administrator can switch it on under Administration → Modules.",
                null, null, null, null, 403, "Switched off", "module-off")));
            Assert.That(counted, Is.EqualTo(new object[] { tag }));
        });
    }

    private async Task<object?> InvokeAsync(CompanyModule module)
    {
        var services = new ServiceCollection().AddSingleton(companyContext).AddSingleton(modules).BuildServiceProvider();
        var http = new DefaultHttpContext { RequestServices = services };
        return await new ModuleEndpointFilter(module).InvokeAsync(
            new DefaultEndpointFilterInvocationContext(http), _ => ValueTask.FromResult<object?>(Passed));
    }
}
