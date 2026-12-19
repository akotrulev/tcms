using System.Reflection;
using System.Text.RegularExpressions;
using Tcms.Http;
using Tcms.Server.UnitTests;

namespace Tcms.ContractTests;

/// <summary>
/// Whether a given arm writes a body is a property of the code that decides it, so these read it: the source for the
/// framework's spellings, the compiled calls for who fills <c>errors</c>, and the mappings themselves for what they say.
/// </summary>
public sealed partial class ErrorBodyPolicyTests
{
    /// <summary>Its map is table to column names, written the way an <c>errors</c> map is.</summary>
    private const string NotAnErrorsMap = "Tcms.Provisioning/ExportRedactions.cs";

    private const string BodilessForbidden = "Results.StatusCode(StatusCodes.Status403Forbidden)";

    /// <summary>Files that name a 4xx or 5xx status other than to hand it to <c>ContainerProblems.For</c>, and why.</summary>
    private static readonly IReadOnlyDictionary<string, string> WritesAStatusByHand = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Tcms.Auth/TcmsAuthenticationMiddleware.cs"] = "the bodiless 401: it must not say which credential condition failed",
        ["Tcms.Auth/Limits/PublicRouteLimitMiddleware.cs"] = "reads a 404 already written, to count it",
        ["Tcms.Documentation/Artifacts/ArtifactEndpoints.cs"] = "a bodiless 403",
        ["Tcms.Documentation/Plans/PlanDocumentEndpoints.cs"] = "two 409 bodies with an extension member, sent as problem+json (029 D16)",
        ["Tcms.Reporting/ReportEndpoints.cs"] = "a bodiless 403",
    };

    /// <summary>
    /// The 403s that write no body, each argued at its site: the report download is typed to bytes, and an artifact write's
    /// refusal has no field to land a sentence on. The Java's third site, the artifact file upload, answers through the
    /// artifact endpoints' mapping here.
    /// </summary>
    private static readonly string[] BodilessForbiddenSites =
        ["Tcms.Documentation/Artifacts/ArtifactEndpoints.cs", "Tcms.Reporting/ReportEndpoints.cs"];

    /// <summary>Refusals that key <c>errors</c> by what stands in the way rather than by an input field.</summary>
    private static readonly string[] BlockerKeyedSites =
    [
        "Tcms.Documentation.Artifacts.ArtifactEndpoints.ForbiddenAtScope",
        "Tcms.Identity.TeamEndpoints.StillInUse",
        "Tcms.Project.ProjectEndpoints.Render",
    ];

    [Test]
    public void Should_RefuseThroughAProblemWriter_When_TheCodeAnswersARefusal()
    {
        var offenders = Sources().SelectMany(source => BackDoor().Matches(source.Text).Select(match => $"{source.File}: {match.Value}"));
        var bodied = Sources().Sum(source => BodiedWriter().Count(source.Text));

        Assert.Multiple(() =>
        {
            Assert.That(bodied, Is.GreaterThan(80), "the spelling of a 400 or 409 has changed");
            Assert.That(offenders, Is.Empty, "a refusal with no body, a second envelope, or a status these rules cannot see");
        });
    }

    [Test]
    public void Should_BeListed_When_AFileNamesAnErrorStatusByHand()
    {
        var found = Sources().Where(source => ErrorStatusByHand().IsMatch(source.Text)).Select(source => source.File);

        Assert.That(found, Is.EquivalentTo(WritesAStatusByHand.Keys));
    }

    [Test]
    public void Should_WriteNoBody_When_TheAnswerIsA404()
    {
        var sites = Sources()
            .SelectMany(source => NotFound().Matches(source.Text).Select(match => (source.File, Argument: match.Groups[1].Value)))
            .ToList();
        var bodied = Sources().Where(source => source.Text.Contains("ContainerProblems.For(StatusCodes.Status404NotFound)", StringComparison.Ordinal));

        Assert.Multiple(() =>
        {
            Assert.That(sites, Has.Count.GreaterThan(80), "the spelling of a 404 has changed");
            Assert.That(sites.Where(site => site.Argument.Length > 0).Select(site => $"{site.File}: {site.Argument}"), Is.Empty);
            Assert.That(bodied.Select(source => source.File), Is.Empty, "the body would say which id failed to resolve");
        });
    }

    [Test]
    public void Should_BeANamedSite_When_A403HasNoBody()
    {
        var found = Sources().Where(source => source.Text.Contains(BodilessForbidden, StringComparison.Ordinal)).Select(source => source.File);
        var sites = Sources().Sum(source =>
            Occurrences(source.Text, "ProblemResults.Forbidden(") + Occurrences(source.Text, BodilessForbidden));

        Assert.Multiple(() =>
        {
            Assert.That(sites, Is.GreaterThan(40), "the spelling of a 403 has changed");
            Assert.That(found, Is.EquivalentTo(BodilessForbiddenSites));
        });
    }

    [Test]
    public void Should_BeANamedSite_When_ErrorsIsKeyedByABlocker()
    {
        var writers = typeof(ProblemResults).GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Where(method => method.Name is nameof(ProblemResults.Conflict) or nameof(ProblemResults.Forbidden)
                && method.GetParameters().Any(parameter => parameter.Name == "errors"))
            .Select(ServerCode.Identity)
            .ToHashSet();

        var callers = ServerCode.Methods()
            .Where(method => CompiledCalls.Of(method).Any(callee => ServerCode.Owns(callee.DeclaringType!) && writers.Contains(ServerCode.Identity(callee))))
            .Select(ServerCode.NameOf);

        Assert.That(callers, Is.EquivalentTo(BlockerKeyedSites), "`errors` keyed by a field goes through BadRequest");
    }

    [Test]
    public void Should_BeASentence_When_AnErrorsValueIsWrittenAsALiteral()
    {
        var values = Sources()
            .Where(source => source.File != NotAnErrorsMap)
            .SelectMany(source => LiteralValue().Matches(source.Text).Select(match => (source.File, Value: match.Groups[1].Value)))
            .ToList();

        Assert.Multiple(() =>
        {
            Assert.That(values, Has.Count.GreaterThan(40), "the way a literal value is written has changed");
            Assert.That(values.Where(value => !Sentence().IsMatch(value.Value)).Select(value => $"{value.File}: {value.Value}"), Is.Empty);
        });
    }

    /// <summary>A client prints <c>name: value</c>, so a value that is a bare datum tells a caller with no screen nothing.</summary>
    [TestCase(1)]
    [TestCase(3)]
    public void Should_SayItInASentence_When_ErrorsIsKeyedByABlocker(int count)
    {
        var scope = Mapping("Tcms.Documentation.Artifacts.ArtifactEndpoints", "Registered", "Tcms.Documentation.Artifacts.ArtifactWrite+ForbiddenAtScope");
        var team = Mapping("Tcms.Identity.TeamEndpoints", "StillInUse", "Tcms.Identity.TeamWrite+StillInUse", count, count);
        var values = Mapping("Tcms.Project.ProjectEndpoints", "Render", "Tcms.Project.ClassificationWrite+HasChildren", count);

        var errors = new[] { scope, team, values }.SelectMany(refusal => refusal.Problem.Errors!).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(errors.Select(error => error.Key), Is.EquivalentTo(new[] { "scope", "grants", "children", "children" }));
            Assert.That(errors.SelectMany(error => error.Value).Where(value => !Sentence().IsMatch(value)), Is.Empty);
        });
    }

    /// <summary>One endpoint mapping, asked what it answers for an outcome built here.</summary>
    private static ProblemResult Mapping(string endpoints, string method, string outcome, params object[] outcomeArguments)
    {
        const BindingFlags Static = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        var made = Activator.CreateInstance(ServerCode.TypeNamed(outcome), outcomeArguments)!;
        var mapping = ServerCode.TypeNamed(endpoints).GetMethods(Static)
            .Single(candidate => candidate.Name == method
                && candidate.GetParameters().Any(parameter => parameter.ParameterType.IsInstanceOfType(made)));
        var arguments = mapping.GetParameters()
            .Select(parameter => parameter.ParameterType.IsInstanceOfType(made) ? made
                : parameter.ParameterType == typeof(Guid) ? Guid.Empty
                : (object)"A detail.")
            .ToArray();
        return (ProblemResult)mapping.Invoke(null, arguments)!;
    }

    private static int Occurrences(string text, string needle) =>
        text.Split(needle, StringSplitOptions.None).Length - 1;

    /// <summary>Every source file under <c>src/</c>, by its path from there.</summary>
    private static IEnumerable<(string File, string Text)> Sources()
    {
        var src = Path.Combine(CommittedSettings.Root().FullName, "src");
        return Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(src, file).Replace(Path.DirectorySeparatorChar, '/'))
            .Where(file => !file.Split('/').Any(part => part is "bin" or "obj"))
            .Select(file => (file, File.ReadAllText(Path.Combine(src, file))));
    }

    [GeneratedRegex(
        @"\bTypedResults\.|\bResults\.(BadRequest|Conflict|UnprocessableEntity|ValidationProblem|Problem|Forbid)\b"
        + @"|\bResults\.StatusCode\((?!StatusCodes\.Status403Forbidden\))|AddProblemDetails\(|new ProblemDetails\b"
        + @"|StatusCode\s*(=|:|\()\s*[45]\d\d\b")]
    private static partial Regex BackDoor();

    [GeneratedRegex(@"(?<!ContainerProblems\.For\()StatusCodes\.Status[45]\d\d")]
    private static partial Regex ErrorStatusByHand();

    [GeneratedRegex(@"\bResults\.NotFound\(([^)]*)\)")]
    private static partial Regex NotFound();

    [GeneratedRegex(@"\bProblemResults\.(BadRequest|Conflict|Unprocessable)\(")]
    private static partial Regex BodiedWriter();

    [GeneratedRegex(@"\[""[\w.]+""\]\s*=\s*\[\s*\$?""((?:[^""\\]|\\.)*)""")]
    private static partial Regex LiteralValue();

    [GeneratedRegex(@"\p{L}{2,} \p{L}+")]
    private static partial Regex Sentence();
}
