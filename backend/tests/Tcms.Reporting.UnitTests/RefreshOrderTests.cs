using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Tcms.Tenancy;

namespace Tcms.Reporting.UnitTests;

/// <summary>The handler and the scheduled pass both refresh the facts and then the rollups, which read what the facts moved.</summary>
[TestFixture]
public sealed class RefreshOrderTests
{
    private static readonly OutboxMessage Message = new(
        new Guid("00000000-0000-7000-8000-000000000001"), "execution", null, OutboxEvents.ResultsChanged, "{}");

    [Test]
    public async Task Should_RefreshFactsThenRollups_When_ResultsChanged()
    {
        var (facts, rollups) = Refreshes();

        await new FactRefreshOnResultsChanged(facts, rollups).HandleAsync(Message, new ResultsChanged(), CancellationToken.None);

        Received.InOrder(() =>
        {
            _ = facts.RefreshAsync(CancellationToken.None);
            _ = rollups.RefreshAsync(CancellationToken.None);
        });
    }

    [Test]
    public async Task Should_LeaveTheRollupsForTheRedelivery_When_TheFactRefreshFails()
    {
        var (facts, rollups) = Refreshes();
        facts.RefreshAsync(CancellationToken.None).ThrowsAsync(new InvalidOperationException("lock timeout"));
        var handler = new FactRefreshOnResultsChanged(facts, rollups);

        Assert.That(
            () => handler.HandleAsync(Message, new ResultsChanged(), CancellationToken.None),
            Throws.InvalidOperationException);
        await rollups.DidNotReceive().RefreshAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Should_RefreshFactsThenRollups_When_TheScheduledPassVisitsACompany()
    {
        var (facts, rollups) = Refreshes();
        await using var company = new ServiceCollection().AddSingleton(facts).AddSingleton(rollups).BuildServiceProvider();

        await ExecutionFactPass.RefreshCompanyAsync(company, CancellationToken.None);

        Received.InOrder(() =>
        {
            _ = facts.RefreshAsync(CancellationToken.None);
            _ = rollups.RefreshAsync(CancellationToken.None);
        });
    }

    private static (IExecutionFactRefresh Facts, IRollupRefresh Rollups) Refreshes() =>
        (Substitute.For<IExecutionFactRefresh>(), Substitute.For<IRollupRefresh>());
}
