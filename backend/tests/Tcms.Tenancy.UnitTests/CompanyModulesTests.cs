using Microsoft.Extensions.DependencyInjection;

namespace Tcms.Tenancy.UnitTests;

/// <summary>The two branches that need no database: no company open, and naming one of the four.</summary>
[TestFixture]
public sealed class CompanyModulesTests
{
    [Test]
    public async Task Should_AnswerAllOffWithoutAQuery_When_NoCompanyIsOpen()
    {
        await using var services = TenancyServices.Build();
        await using var scope = services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterInstance();
        var modules = scope.ServiceProvider.GetRequiredService<ICompanyModules>();

        var read = await modules.ReadAsync(CancellationToken.None);
        var time = await modules.IsOnAsync(CompanyModule.Time, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(read, Is.EqualTo(ModuleSwitches.AllOff));
            Assert.That(time, Is.False);
        });
    }

    [TestCase(CompanyModule.Time)]
    [TestCase(CompanyModule.Staffing)]
    [TestCase(CompanyModule.Clients)]
    [TestCase(CompanyModule.Billing)]
    public void Should_AnswerForThatModuleAlone_When_OneSwitchIsOn(CompanyModule on)
    {
        var switches = new ModuleSwitches(
            Time: on == CompanyModule.Time,
            Staffing: on == CompanyModule.Staffing,
            Clients: on == CompanyModule.Clients,
            Billing: on == CompanyModule.Billing);

        var answers = Enum.GetValues<CompanyModule>().Where(switches.IsOn);

        Assert.That(answers, Is.EqualTo(new[] { on }));
    }

    [Test]
    public void Should_Refuse_When_TheModuleIsNotOneOfTheFour()
    {
        Assert.That(() => ModuleSwitches.AllOn.IsOn((CompanyModule)99), Throws.TypeOf<ArgumentOutOfRangeException>());
    }
}
