using Microsoft.Extensions.DependencyInjection;

namespace Tcms.Tenancy.UnitTests;

[TestFixture]
public sealed class DisplayKeysTests
{
    [TestCase(DisplayKeyEntityType.Case, "CASE")]
    [TestCase(DisplayKeyEntityType.Suite, "SUITE")]
    [TestCase(DisplayKeyEntityType.Plan, "PLAN")]
    [TestCase(DisplayKeyEntityType.Run, "RUN")]
    [TestCase(DisplayKeyEntityType.DocPage, "DOC_PAGE")]
    public void Should_NameTheKeySequenceRow_When_GivenAnEntityType(DisplayKeyEntityType type, string row)
    {
        Assert.That(DisplayKeys.SequenceName(type), Is.EqualTo(row));
    }

    [Test]
    public void Should_Refuse_When_TheEntityTypeIsNotDefined()
    {
        Assert.That(() => DisplayKeys.SequenceName((DisplayKeyEntityType)99), Throws.TypeOf<ArgumentOutOfRangeException>());
    }

    [TestCase(0)]
    [TestCase(-1)]
    public async Task Should_Refuse_When_TheCountIsNotPositive(int count)
    {
        await using var provider = TenancyServices.Build();
        await using var scope = provider.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(Guid.Parse("0193f000-0000-7000-8000-00000000a001"));

        Assert.That(
            () => scope.ServiceProvider.GetRequiredService<IDisplayKeys>().AllocateAsync(DisplayKeyEntityType.Case, count, CancellationToken.None),
            Throws.TypeOf<ArgumentOutOfRangeException>());
    }

    [Test]
    public async Task Should_Refuse_When_NoCompanyIsSet()
    {
        await using var provider = TenancyServices.Build();
        await using var scope = provider.CreateAsyncScope();

        Assert.That(
            () => scope.ServiceProvider.GetRequiredService<IDisplayKeys>().AllocateAsync(DisplayKeyEntityType.Case, 1, CancellationToken.None),
            Throws.TypeOf<CompanyContextMissingException>());
    }
}
