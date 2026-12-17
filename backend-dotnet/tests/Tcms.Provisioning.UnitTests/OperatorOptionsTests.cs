namespace Tcms.Provisioning.UnitTests;

[TestFixture]
public sealed class OperatorOptionsTests
{
    private static readonly string[][] Absent =
    [
        [],
        ["--slug"],
        ["--slug="],
        ["--slug=  "],
        ["--Slug=acme"],
        ["--slug-name=acme"],
        ["slug=acme"],
    ];

    [Test]
    public void Should_ReadTheWholeValue_When_ItHoldsSpacesAndEqualsSigns()
    {
        var options = new OperatorOptions(["--ConnectionStrings:Owner=Host=db", "--name=Acme = Sons"]);

        Assert.That(options.Required("name"), Is.EqualTo("Acme = Sons"));
    }

    [TestCaseSource(nameof(Absent))]
    public void Should_NameTheMissingArgument_When_ItIsAbsentOrBlank(string[] arguments)
    {
        var options = new OperatorOptions(arguments);

        Assert.That(() => options.Required("slug"),
            Throws.TypeOf<OperatorUsageException>().With.Message.EqualTo("Missing required argument --slug"));
    }

    [Test]
    public void Should_RefuseRatherThanPickOne_When_AnArgumentIsRepeated()
    {
        var options = new OperatorOptions(["--slug=acme", "--slug=globex"]);

        Assert.That(() => options.Optional("slug"),
            Throws.TypeOf<OperatorUsageException>().With.Message.EqualTo("--slug was given more than once"));
    }
}
