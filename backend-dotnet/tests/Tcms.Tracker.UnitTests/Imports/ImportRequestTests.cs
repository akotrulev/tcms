using System.Diagnostics.Metrics;
using Microsoft.Extensions.Options;
using Tcms.Http.Contract;
using Tcms.Tracker.Imports;

namespace Tcms.Tracker.UnitTests.Imports;

/// <summary>The request bodies, the settings and the one door to a source.</summary>
[TestFixture]
public sealed class ImportRequestTests
{
    private const string Token = "secret-token";

    private static ImportConnectionBody Body(string? provider = "JIRA_CLOUD", string? token = Token, string? site = "https://203.0.113.7") =>
        new() { Provider = provider, ApiToken = token, SiteUrl = site };

    [Test]
    public void Should_ReadTheConnection_When_ProviderAndTokenAreNamed() =>
        Assert.That(
            Body(site: null).Read(),
            Is.EqualTo(new ImportConnection(null, Token, ImportProvider.JIRA_CLOUD, string.Empty)));

    [TestCase(null, Token)]
    [TestCase("GITLAB", Token)]
    [TestCase("0", Token)]
    [TestCase("JIRA_CLOUD", null)]
    [TestCase("JIRA_CLOUD", " ")]
    [TestCase("JIRA_CLOUD", "two\nlines")]
    public void Should_ReadNothing_When_TheProviderOrTokenCannotBeUsed(string? provider, string? token) =>
        Assert.That(Body(provider, token).Read(), Is.Null);

    [Test]
    public void Should_NotPrintTheToken_When_TheBodyIsInterpolated() =>
        Assert.That($"{Body()}", Does.Not.Contain(Token));

    [Test]
    public void Should_DefaultToTheJavasValues_When_NothingIsConfigured()
    {
        var settings = new ImportSettings();

        Assert.That(
            (settings.MaxIssues, settings.ReadTimeout, settings.RunTimeout, settings.AllowPrivateHosts),
            Is.EqualTo((5000, TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(30), false)));
    }

    [Test]
    public void Should_NameEveryBadKeyAtOnce_When_TheSettingsAreValidated()
    {
        var result = new ImportSettingsValidator().Validate(
            null, new ImportSettings { MaxIssues = 0, ReadTimeout = TimeSpan.FromHours(2), RunTimeout = TimeSpan.Zero });

        Assert.That(result.Failures?.ToList(), Has.Count.EqualTo(3));
    }

    [Test]
    public void Should_FailAtStart_When_ASettingIsOutOfRange()
    {
        using var under = new SourceUnderTest(settings => settings.MaxIssues = -1);

        Assert.That(() => under.Settings, Throws.TypeOf<OptionsValidationException>());
    }

    [Test]
    public void Should_FollowNoRedirectAndKeepTheJavasLimits_When_TheClientIsBuilt()
    {
        using var under = new SourceUnderTest(settings => settings.ReadTimeout = TimeSpan.FromSeconds(7));
        using var client = under.Client();
        using var handler = ImportHttp.Handler();

        Assert.That(
            (handler.AllowAutoRedirect, client.Timeout, client.MaxResponseContentBufferSize),
            Is.EqualTo((false, TimeSpan.FromSeconds(7), 4L * 1024 * 1024)));
    }

    [TestCase("https://203.0.113.7", false, "ok")]
    [TestCase("https://203.0.113.7", true, "unavailable")]
    [TestCase("https://localhost", false, "refused")]
    public async Task Should_CountTheCallByProviderAndOutcome_When_ASourceIsAsked(string site, bool fails, string outcome)
    {
        using var under = new SourceUnderTest();
        var connection = new ImportConnection(null, Token, ImportProvider.AZURE_DEVOPS, site);
        var counted = new List<string>();
        using var listener = Listening(counted);

        try
        {
            await under.Sources.CallAsync(
                connection,
                _ => fails ? throw new ImportSourceUnavailableException("down") : Task.FromResult(1),
                CancellationToken.None);
        }
        catch (Exception expected) when (expected is ImportSourceUnavailableException or ImportUrlRefusedException)
        {
            await TestContext.Out.WriteLineAsync(expected.Message);
        }

        Assert.That(counted, Does.Contain($"azure_devops/{outcome}"));
    }

    private static MeterListener Listening(List<string> counted)
    {
        var listener = new MeterListener
        {
            InstrumentPublished = static (instrument, meters) =>
            {
                if (instrument.Name == "tcms.tracker.import.source_calls")
                {
                    meters.EnableMeasurementEvents(instrument);
                }
            },
        };
        listener.SetMeasurementEventCallback<long>((_, _, tags, _) =>
        {
            var byName = tags.ToArray().ToDictionary(tag => tag.Key, tag => tag.Value);
            lock (counted)
            {
                counted.Add($"{byName["provider"]}/{byName["outcome"]}");
            }
        });
        listener.Start();
        return listener;
    }
}
