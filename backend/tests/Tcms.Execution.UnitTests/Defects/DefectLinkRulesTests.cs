using Microsoft.AspNetCore.Http;
using NSubstitute;
using Tcms.Execution.Defects;
using Tcms.Http;
using Tcms.Project;

namespace Tcms.Execution.UnitTests.Defects;

/// <summary>What a defect link refuses, which tracker it is stored under, and how a refusal is answered.</summary>
[TestFixture]
public sealed class DefectLinkRulesTests
{
    private const string Address = "https://tracker.acme.test/browse/PAY-991";

    private static readonly Guid Project = new("00000000-0000-0000-0000-0000000000b0");
    private static readonly Guid Binding = new("00000000-0000-0000-0000-0000000000c0");

    private static string? UrlError(string? url) =>
        DefectLinkRules.Validate(new DefectLinkBody(null, "PAY-991", url)).GetValueOrDefault("url")?.Single();

    [TestCase(Address)]
    [TestCase("  HTTP://tracker:8080/x?a=%20b#c  ")]
    [TestCase("https://[::1]/browse/1")]
    public void Should_Accept_When_TheAddressNamesAWebSite(string url) => Assert.That(UrlError(url), Is.Null);

    [TestCase(null, "Give the address of the defect.")]
    [TestCase("   ", "Give the address of the defect.")]
    [TestCase("javascript:alert(document.cookie)", "Links must start with http:// or https://.")]
    [TestCase("data:text/html,x", "Links must start with http:// or https://.")]
    [TestCase("ftp://tracker/x", "Links must start with http:// or https://.")]
    [TestCase("tracker.acme.test/x", "Links must start with http:// or https://.")]
    [TestCase("https://tracker/a b", "That is not a valid address.")]
    [TestCase("https://tracker/a\\b", "That is not a valid address.")]
    [TestCase("https://tracker/<script>", "That is not a valid address.")]
    [TestCase("https://tracker/100%", "That is not a valid address.")]
    [TestCase("https://tracker/a#b#c", "That is not a valid address.")]
    [TestCase("://tracker", "That is not a valid address.")]
    [TestCase("https://[nonsense", "That is not a valid address.")]
    [TestCase("http:tracker", "That address names no site.")]
    [TestCase("http:///browse", "That address names no site.")]
    public void Should_SayWhy_When_TheAddressIsRefused(string? url, string expected) =>
        Assert.That(UrlError(url), Is.EqualTo(expected));

    [TestCase(null)]
    [TestCase("  ")]
    public void Should_AskForTheKey_When_ItIsBlank(string? key)
    {
        var errors = DefectLinkRules.Validate(new DefectLinkBody(null, key, Address));

        Assert.That(errors.Keys, Is.EqualTo(new[] { "externalKey" }));
    }

    [Test]
    public async Task Should_StoreExternalWithoutAsking_When_NoBindingIsNamed()
    {
        var bindings = Substitute.For<ITrackerBindingDirectory>();

        var provider = await DefectLinkService.ProviderOfAsync(bindings, Project, null, CancellationToken.None);

        Assert.That(provider, Is.EqualTo("EXTERNAL"));
        Assert.That(bindings.ReceivedCalls(), Is.Empty);
    }

    [TestCase(true, "JIRA_CLOUD")]
    [TestCase(false, "EXTERNAL")]
    public async Task Should_StoreTheBindingsProvider_When_TheProjectHasIt(bool held, string expected)
    {
        var bindings = Substitute.For<ITrackerBindingDirectory>();
        bindings.ResolveAsync(Project, Binding, Arg.Any<CancellationToken>())
            .Returns(held ? new TrackerTarget(Binding, "JIRA_CLOUD", "acme.atlassian.net") : null);

        var provider = await DefectLinkService.ProviderOfAsync(bindings, Project, Binding, CancellationToken.None);

        Assert.That(provider, Is.EqualTo(expected));
    }

    [Test]
    public void Should_AnswerEachRefusalWithItsStatus_When_AWriteIsRefused()
    {
        var errors = DefectLinkRules.Validate(new DefectLinkBody(null, null, null));

        Assert.Multiple(() =>
        {
            Assert.That(Status(DefectLinkEndpoints.Refusal(new DefectLinkWrite.NotFound())), Is.EqualTo(404));
            Assert.That(Status(DefectLinkEndpoints.Refusal(new DefectLinkWrite.Invalid(errors))), Is.EqualTo(400));
            Assert.That(Status(DefectLinkEndpoints.Refusal(new DefectLinkWrite.RunClosed())), Is.EqualTo(409));
            Assert.That(
                ((ProblemResult)DefectLinkEndpoints.Refusal(new DefectLinkWrite.Invalid(errors))).Problem.Title,
                Is.EqualTo("That link cannot be saved"));
            Assert.That(() => DefectLinkEndpoints.Refusal(new DefectLinkWrite.Unlinked()), Throws.InvalidOperationException);
        });
    }

    private static int? Status(IResult result) => ((IStatusCodeHttpResult)result).StatusCode;
}
