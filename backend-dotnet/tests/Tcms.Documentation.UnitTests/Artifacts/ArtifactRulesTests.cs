using Tcms.Documentation.Artifacts;
using Tcms.Documentation.Persistence;

namespace Tcms.Documentation.UnitTests.Artifacts;

/// <summary>The register's cross-field rules, over facts given rather than read.</summary>
[TestFixture]
public sealed class ArtifactRulesTests
{
    private static readonly ArtifactFacts Nothing = new(false, false, null, null);
    private static readonly Guid Page = new("ac003000-0000-4000-8000-000000000001");

    private static ArtifactBody Link =>
        new("PROJECT", null, " Compliance ", "EXTERNAL_URL", " Guide ", "  ", null, " https://docs.example.test ", null, null, null);

    [Test]
    public void Should_TrimAndKeepOnlyTheKindsTarget_When_TheRegistrationIsSound()
    {
        var check = ArtifactRules.Validate(Link, false, Nothing);

        Assert.That(
            ((ArtifactCheck.Registration)check).Artifact,
            Is.EqualTo(new NewArtifact(
                "PROJECT", null, "EXTERNAL_URL", "Compliance", "Guide", null, null, "https://docs.example.test", null, false)));
    }

    [Test]
    public void Should_KeepThePlanThePageAndTheFlag_When_APlansPageReferenceIsSound()
    {
        var body = Link with
        {
            Scope = "PLAN",
            PlanId = ArtifactRows.Plan,
            Kind = "DOC_PAGE_REF",
            DocPageId = Page,
            Url = null,
            WriteOnce = true,
        };

        var check = ArtifactRules.Validate(body, false, Nothing with { PlanExists = true, PageIsLive = true });

        var registration = ((ArtifactCheck.Registration)check).Artifact;
        Assert.That(
            (registration.PlanId, registration.DocPageId, registration.ExternalUrl, registration.WriteOnce),
            Is.EqualTo(((Guid?)ArtifactRows.Plan, (Guid?)Page, (string?)null, true)));
    }

    [Test]
    public void Should_PinTheRenderedArtifact_When_TheReportHasOne()
    {
        var body = Link with { Kind = "GENERATED_REPORT", Url = null, ReportJobId = Page };

        var check = ArtifactRules.Validate(body, false, Nothing with { ReportArtifactId = ArtifactRows.Replacement });

        Assert.That(((ArtifactCheck.Registration)check).Artifact.ReportArtifactId, Is.EqualTo(ArtifactRows.Replacement));
    }

    [Test]
    public void Should_NameTheScopeAndTheKind_When_NeitherIsOneOfTheContracts()
    {
        var errors = Errors(Link with { Scope = "project", Kind = "PDF" }, false, Nothing);

        Assert.That(errors.Keys, Is.EqualTo(new[] { "scope", "kind" }));
    }

    [Test]
    public void Should_RefuseEveryFieldOverItsLength_When_TheWordsAreTooLong()
    {
        var body = Link with
        {
            Title = new string('t', 201),
            Category = new string('c', 61),
            Description = new string('d', 2001),
            Url = "https://x.test/" + new string('u', 2000),
        };

        Assert.That(Errors(body, false, Nothing).Keys, Is.EqualTo(new[] { "title", "category", "description", "url" }));
    }

    [TestCase("DOC_PAGE_REF", null, "https://x.test", "docPageId,url")]
    [TestCase("EXTERNAL_URL", "page", "ftp://x.test", "url,docPageId")]
    [TestCase("FILE", "page", "https://x.test", "kind,docPageId,url")]
    [TestCase("GENERATED_REPORT", "page", "https://x.test", "reportJobId,docPageId,url")]
    public void Should_RefuseAnothersTarget_When_TheKindTakesItsOwn(string kind, string? page, string url, string refused)
    {
        var body = Link with { Kind = kind, DocPageId = page is null ? null : Page, Url = url };

        Assert.That(Errors(body, false, Nothing).Keys, Is.EqualTo(refused.Split(',')));
    }

    [Test]
    public void Should_AcceptAFile_When_TheBytesCameWithIt()
    {
        var body = new ArtifactFileBody("PROJECT", null, "Compliance", "Guide", null, true, null).AsRegistration();

        var registration = ((ArtifactCheck.Registration)ArtifactRules.Validate(body, true, Nothing)).Artifact;

        Assert.That((registration.Kind, registration.WriteOnce), Is.EqualTo((ArtifactKinds.File, true)));
    }

    [TestCase("http://x", true)]
    [TestCase("HTTPS://docs.example.test/a?b=1#c", true)]
    [TestCase("https:opaque", true)]
    [TestCase("https:", false)]
    [TestCase("https://", false)]
    [TestCase("https:#top", false)]
    [TestCase("https://#top", true)]
    [TestCase("https://x.test/a b", false)]
    [TestCase("javascript:alert(1)", false)]
    [TestCase("data:text/html,x", false)]
    [TestCase("docs.example.test", false)]
    public void Should_StoreOnlyWhatAnAnchorMayOpen_When_ALinkIsSent(string url, bool accepted) =>
        Assert.That(ArtifactRules.Validate(Link with { Url = url }, false, Nothing) is ArtifactCheck.Registration, Is.EqualTo(accepted));

    [Test]
    public void Should_RefuseTheReplacement_When_ThePlanDiffers()
    {
        var replaced = ArtifactRows.Registered(ArtifactScopes.Plan, ArtifactRows.Plan);
        var body = Link with { Scope = "PLAN", PlanId = ArtifactRows.Replacement, Supersedes = ArtifactRows.Id };

        var errors = Errors(body, false, Nothing with { PlanExists = true, Replaced = replaced });

        Assert.That(errors["supersedes"].Single(), Does.Contain("the same scope, and the same plan"));
    }

    [Test]
    public void Should_ReportTheThreeFields_When_ACorrectionIsEmptyOrTooLong()
    {
        var check = ArtifactRules.ValidateCorrection(new ArtifactEditBody(null, " ", new string('d', 2001)));

        Assert.That(((ArtifactCheck.Invalid)check).Errors.Keys, Is.EqualTo(new[] { "title", "category", "description" }));
    }

    [Test]
    public void Should_ClearTheDescription_When_ACorrectionSendsBlank()
    {
        var check = ArtifactRules.ValidateCorrection(new ArtifactEditBody(" Guide ", "Tooling", " "));

        Assert.That(check, Is.EqualTo(new ArtifactCheck.Correction("Guide", "Tooling", null)));
    }

    [TestCase("PROJECT", false, null)]
    [TestCase("PLAN", true, null)]
    [TestCase("PLAN", false, "planId")]
    [TestCase("PROJECT", true, "planId")]
    [TestCase("plan", true, "scope")]
    public void Should_RefuseTheRead_When_TheScopeAndThePlanDisagree(string scope, bool plan, string? field)
    {
        var errors = ArtifactService.ScopeErrors(scope, plan ? ArtifactRows.Plan : null);

        Assert.That(errors?.Keys.Single(), Is.EqualTo(field));
    }

    private static IReadOnlyDictionary<string, IReadOnlyList<string>> Errors(ArtifactBody body, bool hasUpload, ArtifactFacts facts) =>
        ((ArtifactCheck.Invalid)ArtifactRules.Validate(body, hasUpload, facts)).Errors;
}
