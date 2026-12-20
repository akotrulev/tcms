using Tcms.Documentation.Links;

namespace Tcms.Documentation.UnitTests.Links;

/// <summary>What <c>POST …/external-links</c> refuses, field by field.</summary>
[TestFixture]
public sealed class ExternalLinkRulesTests
{
    private const string Sha = "4f9c2b1";

    private static readonly ExternalLinkBody Git =
        new("EXTERNAL_GIT", null, "acme/checkout-service", "src/Refund.java", 4, 9, Sha, null);

    private static readonly ExternalLinkBody Url =
        new("EXTERNAL_URL", null, null, null, null, null, null, "https://wiki.acme.test/refunds");

    private static IEnumerable<TestCaseData> Accepted()
    {
        yield return new TestCaseData(Git).SetArgDisplayNames("a range");
        yield return new TestCaseData(Git with { LineStart = null, LineEnd = null }).SetArgDisplayNames("a whole file");
        yield return new TestCaseData(Git with { LineEnd = null }).SetArgDisplayNames("an open range");
        yield return new TestCaseData(Git with { LineEnd = 4 }).SetArgDisplayNames("one line");
        yield return new TestCaseData(Git with { TargetKind = " external_git ", CommitSha = $" {Sha} ", Relationship = "references" })
            .SetArgDisplayNames("loosely spelled");
        yield return new TestCaseData(Url).SetArgDisplayNames("a URL");
    }

    private static IEnumerable<TestCaseData> Refused()
    {
        yield return Case(Git with { TargetKind = null }, "targetKind");
        yield return Case(Git with { TargetKind = "DOC_BLOCK", Repo = null }, "targetKind");
        yield return Case(Git with { Relationship = "PROVES" }, "relationship");
        yield return Case(Git with { Repo = " " }, "repo");
        yield return Case(Git with { Path = null }, "path");
        yield return Case(Git with { CommitSha = "" }, "commitSha");
        yield return Case(Git with { CommitSha = "release/4.3" }, "commitSha");
        yield return Case(Git with { LineStart = null }, "lineStart");
        yield return Case(Git with { LineStart = 0 }, "lineStart");
        yield return Case(Git with { LineEnd = 3 }, "lineEnd");
        yield return Case(Git with { Url = "https://wiki.acme.test" }, "url");
        yield return Case(Git with { Repo = null, Path = null, CommitSha = null }, "commitSha", "path", "repo");
        yield return Case(Url with { Url = null }, "url");
        yield return Case(Url with { Url = "javascript:alert(1)" }, "url");
        yield return Case(Url with { Repo = "r", Path = "p", LineStart = 1, LineEnd = 2, CommitSha = Sha },
            "commitSha", "lineEnd", "lineStart", "path", "repo");

        static TestCaseData Case(ExternalLinkBody body, params string[] fields) =>
            new TestCaseData(body, fields).SetArgDisplayNames(string.Join('+', fields), body.ToString());
    }

    [TestCaseSource(nameof(Accepted))]
    public void Should_ReportNothing_When_TheBodyNamesATarget(object body) =>
        Assert.That(ExternalLinkService.Validate((ExternalLinkBody)body), Is.Empty);

    [TestCaseSource(nameof(Refused))]
    public void Should_NameEveryWrongField_When_TheBodyIsRefused(object body, string[] fields) =>
        Assert.That(ExternalLinkService.Validate((ExternalLinkBody)body).Keys, Is.EquivalentTo(fields));
}
