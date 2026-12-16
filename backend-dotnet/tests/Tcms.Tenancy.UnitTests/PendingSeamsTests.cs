using Microsoft.Extensions.DependencyInjection;

namespace Tcms.Tenancy.UnitTests;

[TestFixture]
public sealed class PendingSeamsTests
{
    [Test]
    public async Task Should_FailLoudly_When_TheOutboxIsUsedBeforeB5()
    {
        await using var provider = TenancyServices.Build();
        await using var scope = provider.CreateAsyncScope();
        var outbox = scope.ServiceProvider.GetRequiredService<IOutbox>();

        Assert.Multiple(() =>
        {
            Assert.That(() => outbox.Record("run", aggregateId: null, "execution.run_closed", new { runs = 1 }), Throws.TypeOf<NotImplementedException>());
            Assert.That(() => outbox.RecordCoalescedAsync("execution.results_changed", CancellationToken.None), Throws.TypeOf<NotImplementedException>());
        });
    }

    [Test]
    public async Task Should_FailLoudly_When_DisplayKeysAreAllocatedBeforeB5()
    {
        await using var provider = TenancyServices.Build();
        await using var scope = provider.CreateAsyncScope();
        var displayKeys = scope.ServiceProvider.GetRequiredService<IDisplayKeys>();

        Assert.That(
            () => displayKeys.AllocateAsync(DisplayKeyEntityType.Case, 1, CancellationToken.None),
            Throws.TypeOf<NotImplementedException>());
    }

    [Test]
    public async Task Should_ResolveTheSameContextForReadersAndTheSetter_When_InOneScope()
    {
        await using var provider = TenancyServices.Build();
        await using var scope = provider.CreateAsyncScope();

        Assert.That(scope.ServiceProvider.GetRequiredService<ICompanyContext>(), Is.SameAs(scope.ServiceProvider.GetRequiredService<CompanyContext>()));
    }
}
