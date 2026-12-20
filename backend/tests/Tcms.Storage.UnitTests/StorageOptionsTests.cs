using Microsoft.Extensions.Options;

namespace Tcms.Storage.UnitTests;

[TestFixture]
public sealed class StorageOptionsTests
{
    [Test]
    public void Should_CarryTheDocumentedDefaults_When_NothingIsConfigured()
    {
        var options = new StorageOptions();

        Assert.Multiple(() =>
        {
            Assert.That(options.Evidence.Root, Is.EqualTo("/var/lib/tcms/evidence"));
            Assert.That(options.Reports.Root, Is.EqualTo("/var/lib/tcms/reports"));
            Assert.That(options.RawReports.Root, Is.EqualTo("/var/lib/tcms/raw-reports"));
            Assert.That(options.MaxFileBytes, Is.EqualTo(104_857_600));
            Assert.That(options.MaxRequestBytes, Is.EqualTo(110_100_480));
            Assert.That(options.MinFreePercent, Is.EqualTo(5));
            Assert.That(options.WarnFreePercent, Is.EqualTo(10));
        });
    }

    [Test]
    public void Should_HaveNoFailures_When_TheDefaultsAreUsed()
    {
        Assert.That(new StorageOptionsValidator().Validate(null, new StorageOptions()).Succeeded, Is.True);
    }

    [Test]
    public void Should_ListEveryFailureByKey_When_SeveralOptionsAreWrong()
    {
        var options = new StorageOptions
        {
            Evidence = new StorageRootOptions { Root = " " },
            Reports = new StorageRootOptions { Root = "" },
            RawReports = new StorageRootOptions { Root = "" },
            MaxFileBytes = 0,
        };

        Assert.That(StorageOptionsValidator.Failures(options).Select(failure => failure.Split(' ')[0]), Is.EqualTo(new[]
        {
            "Storage:Evidence:Root",
            "Storage:Reports:Root",
            "Storage:RawReports:Root",
            "Storage:MaxFileBytes",
        }));
    }

    [TestCase(-1, "Storage:MinFreePercent", "Storage:WarnFreePercent")]
    [TestCase(101, "Storage:MinFreePercent", "Storage:WarnFreePercent")]
    public void Should_RefuseBothPercentages_When_TheyAreOutOfRange(int percent, string minimum, string warning)
    {
        var options = new StorageOptions { MinFreePercent = percent, WarnFreePercent = percent };

        Assert.That(StorageOptionsValidator.Failures(options).Select(failure => failure.Split(' ')[0]), Is.EqualTo(new[] { minimum, warning }));
    }

    [TestCase(0)]
    [TestCase(100)]
    public void Should_AcceptThePercentages_When_TheyAreAtAnEnd(int percent)
    {
        var options = new StorageOptions { MinFreePercent = percent, WarnFreePercent = percent };

        Assert.That(StorageOptionsValidator.Failures(options), Is.Empty);
    }

    [TestCase(10, 10)]
    [TestCase(10, 9)]
    public void Should_RefuseTheRequestLimit_When_ItIsNotLargerThanTheFileLimit(long file, long request)
    {
        var options = new StorageOptions { MaxFileBytes = file, MaxRequestBytes = request };

        Assert.That(
            new StorageOptionsValidator().Validate(null, options).Failures,
            Has.One.StartsWith($"Storage:MaxRequestBytes ({request}) must be larger than Storage:MaxFileBytes ({file})"));
    }

    [Test]
    public void Should_Fail_When_TheValidatorIsGivenWrongOptions()
    {
        var result = new StorageOptionsValidator().Validate(Options.DefaultName, new StorageOptions { MaxFileBytes = -1 });

        Assert.That(result.Failed, Is.True);
    }

    [TestCase(StorageRoot.Evidence, "evidence")]
    [TestCase(StorageRoot.Reports, "reports")]
    [TestCase(StorageRoot.RawReports, "raw-reports")]
    public void Should_UseTheStableWord_When_ARootIsLabelled(StorageRoot root, string label)
    {
        Assert.That(root.Label(), Is.EqualTo(label));
    }

    [Test]
    public void Should_Refuse_When_ALabelIsAskedOfANonMember()
    {
        Assert.That(() => ((StorageRoot)99).Label(), Throws.InstanceOf<ArgumentOutOfRangeException>());
    }
}
