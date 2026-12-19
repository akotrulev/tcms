using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Tcms.Repository.Health;

namespace Tcms.Repository.UnitTests.Health;

/// <summary><c>Tcms:CaseHealth</c>: the Java <c>CaseHealthProperties</c> defaults, the binding, and the refusal of a window that is not positive.</summary>
[TestFixture]
public sealed class CaseHealthOptionsTests
{
    private static readonly CaseHealthOptionsValidator Validator = new();

    [Test]
    public void Should_DefaultToTheJavaWindowsAndOn_When_NothingIsConfigured()
    {
        var options = new CaseHealthOptions();

        Assert.Multiple(() =>
        {
            Assert.That(options.Enabled, Is.True);
            Assert.That(options.LongUnexecuted, Is.EqualTo(TimeSpan.FromDays(90)));
            Assert.That(options.StaleAutomation, Is.EqualTo(TimeSpan.FromDays(14)));
        });
    }

    [Test]
    public async Task Should_BindTheSection_When_ItIsConfigured()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Tcms:CaseHealth:LongUnexecuted"] = "30.00:00:00",
            ["Tcms:CaseHealth:StaleAutomation"] = "7.00:00:00",
            ["Tcms:CaseHealth:Enabled"] = "false",
        }).Build();
        await using var provider = RepositoryServices.Build(configuration);

        var options = provider.GetRequiredService<IOptions<CaseHealthOptions>>().Value;

        Assert.Multiple(() =>
        {
            Assert.That(options.LongUnexecuted, Is.EqualTo(TimeSpan.FromDays(30)));
            Assert.That(options.StaleAutomation, Is.EqualTo(TimeSpan.FromDays(7)));
            Assert.That(options.Enabled, Is.False);
        });
    }

    [Test]
    public void Should_Accept_When_BothWindowsArePositive()
    {
        Assert.That(Validator.Validate(null, new CaseHealthOptions()).Succeeded, Is.True);
    }

    [TestCase("0.00:00:00", "14.00:00:00", "LongUnexecuted")]
    [TestCase("-1.00:00:00", "14.00:00:00", "LongUnexecuted")]
    [TestCase("90.00:00:00", "0.00:00:00", "StaleAutomation")]
    [TestCase("90.00:00:00", "-1.00:00:00", "StaleAutomation")]
    public void Should_RefuseAndNameTheKey_When_AWindowIsNotPositive(string longUnexecuted, string staleAutomation, string named)
    {
        var result = Validator.Validate(
            null,
            new CaseHealthOptions { LongUnexecuted = TimeSpan.Parse(longUnexecuted, System.Globalization.CultureInfo.InvariantCulture), StaleAutomation = TimeSpan.Parse(staleAutomation, System.Globalization.CultureInfo.InvariantCulture) });

        Assert.Multiple(() =>
        {
            Assert.That(result.Failed, Is.True);
            Assert.That(result.FailureMessage, Does.Contain("Tcms:CaseHealth:" + named));
        });
    }

    [Test]
    public void Should_ListBothFailures_When_NeitherWindowIsPositive()
    {
        var result = Validator.Validate(null, new CaseHealthOptions { LongUnexecuted = TimeSpan.Zero, StaleAutomation = TimeSpan.Zero });

        Assert.That(result.Failures?.Count(), Is.EqualTo(2));
    }
}
