using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy;

namespace Tcms.Reporting.UnitTests;

/// <summary>The parts of the two sources that answer without a database: the host's connection string is one nothing opens.</summary>
[TestFixture]
public sealed class ReportingSourceTests
{
    private static readonly Guid Project = new("00000000-0000-7000-8000-000000000001");

    [Test]
    public async Task Should_AskNothing_When_NoIdsAreGiven()
    {
        await using var provider = ReportingServices.Build();
        await using var scope = provider.CreateAsyncScope();
        var source = scope.ServiceProvider.GetRequiredService<IExecutionSource>();

        var labels = await source.CaseLabelsAsync(Project, [], CancellationToken.None);
        var numbers = await source.CaseVersionNumbersAsync(Project, [], CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(labels, Is.Empty);
            Assert.That(numbers, Is.Empty);
        });
    }

    [Test]
    public async Task Should_RefuseTheRefresh_When_TheScopeIsTheInstance()
    {
        await using var provider = ReportingServices.Build();
        await using var scope = provider.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterInstance();

        Assert.Multiple(() =>
        {
            Assert.That(
                () => scope.ServiceProvider.GetRequiredService<IExecutionFactRefresh>().RefreshAsync(CancellationToken.None),
                Throws.TypeOf<CompanyContextMissingException>());
            Assert.That(
                () => scope.ServiceProvider.GetRequiredService<IRollupRefresh>().RefreshAsync(CancellationToken.None),
                Throws.TypeOf<CompanyContextMissingException>());
        });
    }

    [TestCase("2", 2)]
    [TestCase("-1", -1)]
    [TestCase("h2", null)]
    [TestCase("1.5", null)]
    [TestCase(" 2", null)]
    [TestCase("", null)]
    [TestCase(null, null)]
    public void Should_ReadAHeadingLevel_When_ItIsAnInteger(string? stored, int? level) =>
        Assert.That(DocumentationSource.LevelOf(stored), Is.EqualTo(level));

    [TestCase(null, "")]
    [TestCase("Refunds", "Refunds")]
    public void Should_ReadABlockWithNoTextAsEmpty_When_Mapped(string? stored, string text)
    {
        var block = DocumentationSource.BlockOf(new(Project, 2, "heading", stored, "1"));

        Assert.That(block.Text, Is.EqualTo(text));
    }
}
