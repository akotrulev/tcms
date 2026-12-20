namespace Tcms.Provisioning.UnitTests;

/// <summary>
/// <c>export-company</c>'s arguments and report. The argument cases are the Java <c>ExportCompanyCommandTest</c>'s; the one
/// that can hurt is <c>--out</c>, which decides where an archive of client data lands.
/// </summary>
[TestFixture]
public sealed class ExportCompanyCommandTests
{
    private static readonly ExportCompanyResult Complete = new("acme.zip", 2048, 80, 310, 2, [], 0);

    [TestCase("/var/backups/acme.zip")]
    [TestCase("acme.zip")]
    public void Should_KeepThePathAsTyped_When_BothArgumentsAreGiven(string path)
    {
        var parsed = ExportCompanyCommand.Parse(new OperatorOptions(["--slug=acme", $"--out={path}"]));

        Assert.That(parsed, Is.EqualTo(("acme", path)));
    }

    [TestCase("--out=/tmp/acme.zip", "--slug")]
    [TestCase("--slug=acme", "--out")]
    public void Should_NameTheMissingArgument_When_OneIsAbsent(string given, string missing)
    {
        Assert.That(() => ExportCompanyCommand.Parse(new OperatorOptions([given])),
            Throws.TypeOf<OperatorUsageException>().With.Message.EqualTo($"Missing required argument {missing}"));
    }

    [Test]
    public void Should_TreatABlankValueAsMissing_When_TheSlugIsEmpty()
    {
        Assert.That(() => ExportCompanyCommand.Parse(new OperatorOptions(["--slug=", "--out=/tmp/acme.zip"])),
            Throws.TypeOf<OperatorUsageException>().With.Message.Contains("--slug"));
    }

    [TestCase("--slug=other")]
    [TestCase("--out=/tmp/b.zip")]
    public void Should_RefuseRatherThanPickOne_When_AnArgumentIsRepeated(string repeated)
    {
        Assert.That(() => ExportCompanyCommand.Parse(new OperatorOptions(["--slug=acme", "--out=/tmp/a.zip", repeated])),
            Throws.TypeOf<OperatorUsageException>().With.Message.Contains("more than once"));
    }

    [Test]
    public void Should_ExitZeroWithTheUnreferencedCount_When_TheArchiveIsComplete()
    {
        var answer = ExportCompanyCommand.Report(Complete);

        Assert.Multiple(() =>
        {
            Assert.That(answer.ExitCode, Is.EqualTo(OperatorExitCodes.Ok));
            Assert.That(answer.Lines, Is.EqualTo(new[]
            {
                "Archive: acme.zip (2048 bytes)",
                "  80 tables, 310 rows",
                "  2 files",
                "  0 unreferenced file(s) under this company's prefix, listed in manifest.json and NOT archived",
            }), "printed at zero too: a number seen on every run is one noticed when it changes");
        });
    }

    [Test]
    public void Should_ExitThreeNamingEachRow_When_BytesAreMissing()
    {
        var answer = ExportCompanyCommand.Report(Complete with
        {
            Missing = [new("attachment", "a1", "k1"), new("report_artifact", "r1", "k2")],
        });

        Assert.Multiple(() =>
        {
            Assert.That(answer.ExitCode, Is.EqualTo(OperatorExitCodes.Incomplete));
            Assert.That(answer.Lines, Has.Some.StartsWith("INCOMPLETE — 2 row(s) name bytes that are not on disk."));
            Assert.That(answer.Lines.TakeLast(2), Is.EqualTo(new[] { "  attachment a1", "  report_artifact r1" }));
        });
    }
}
