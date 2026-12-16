using System.Text.Json;
using System.Transactions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tcms.Tenancy.Persistence;

namespace Tcms.Tenancy.UnitTests;

/// <summary>The outbox's refusals and its unit-of-work behaviour, before any database is reached.</summary>
[TestFixture]
public sealed class OutboxProducerTests
{
    private static readonly Guid Acme = Guid.Parse("0193f000-0000-7000-8000-00000000a001");

    [Test]
    public async Task Should_AddAPendingRowToTheCallersUnitOfWork_When_AnEventIsRecorded()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 16, 9, 0, 0, TimeSpan.Zero));
        await using var provider = TenancyServices.Build(time: time);
        await using var scope = provider.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(Acme);

        scope.ServiceProvider.GetRequiredService<IOutbox>().Record("run", aggregateId: null, "execution.run_completed", new { RunCount = 1 });

        var added = scope.ServiceProvider.GetRequiredService<TcmsDbContext>().Set<OutboxEntry>().Local.Single();
        Assert.Multiple(() =>
        {
            Assert.That(added.CompanyId, Is.EqualTo(Acme), "from the scope, never a parameter");
            Assert.That(added.Payload, Is.EqualTo("""{"runCount":1}"""), "TcmsJson's camelCase, the one serializer configuration");
            Assert.That(added.CreatedAt, Is.EqualTo(time.GetUtcNow().UtcDateTime));
        });
    }

    [Test]
    public async Task Should_Refuse_When_NoCompanyIsSet()
    {
        await using var provider = TenancyServices.Build();
        await using var scope = provider.CreateAsyncScope();
        var outbox = scope.ServiceProvider.GetRequiredService<IOutbox>();

        Assert.Multiple(() =>
        {
            Assert.That(() => outbox.Record("run", null, "execution.run_completed", new { Runs = 1 }), Throws.TypeOf<CompanyContextMissingException>());
            Assert.That(() => outbox.RecordCoalescedAsync("execution.results_changed", CancellationToken.None), Throws.TypeOf<CompanyContextMissingException>());
        });
    }

    [Test]
    public async Task Should_FailTheProducer_When_ThePayloadCannotBeSerialized()
    {
        await using var provider = TenancyServices.Build();
        await using var scope = provider.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(Acme);
        var outbox = scope.ServiceProvider.GetRequiredService<IOutbox>();

        Assert.That(() => outbox.Record("run", null, "execution.run_completed", typeof(string)), Throws.InvalidOperationException.With.Message.Contains("execution.run_completed"));
    }

    [Test]
    public async Task Should_RecordOnce_When_TheUnitOfWorkAlreadyHoldsAnUnclaimedCoalescedEvent()
    {
        await using var provider = TenancyServices.Build();
        await using var scope = provider.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(Acme);
        var outbox = scope.ServiceProvider.GetRequiredService<IOutbox>();
        outbox.Record(Outbox.CompanyAggregate, null, "execution.results_changed", new { });

        await outbox.RecordCoalescedAsync("execution.results_changed", CancellationToken.None);

        Assert.That(scope.ServiceProvider.GetRequiredService<TcmsDbContext>().Set<OutboxEntry>().Local, Has.Count.EqualTo(1));
    }

    [Test]
    public async Task Should_RefuseToDispatch_When_AnAmbientTransactionIsOpen()
    {
        await using var provider = TenancyServices.Build();
        await using var scope = provider.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(Acme);
        var dispatcher = scope.ServiceProvider.GetRequiredService<OutboxDispatcher>();
        using var ambient = new TransactionScope(TransactionScopeAsyncFlowOption.Enabled);

        Assert.That(() => dispatcher.DispatchDueAsync(CancellationToken.None), Throws.InvalidOperationException.With.Message.Contains("must not run inside a transaction"));
    }

    [Test]
    public async Task Should_RefuseToDispatch_When_NoCompanyIsSet()
    {
        await using var provider = TenancyServices.Build();
        await using var scope = provider.CreateAsyncScope();
        var dispatcher = scope.ServiceProvider.GetRequiredService<OutboxDispatcher>();

        Assert.That(() => dispatcher.DispatchDueAsync(CancellationToken.None), Throws.TypeOf<CompanyContextMissingException>());
    }

    [Test]
    public async Task Should_ReadThePayloadAsTheHandlersTypeAndInvokeIt_When_Registered()
    {
        var handler = new NoteHandler();
        await using var provider = TenancyServices.Build(customize: services =>
        {
            services.AddSingleton(handler);
            services.AddOutboxHandler<Note, NoteHandler>("test.note");
        });
        var registration = provider.GetServices<OutboxHandlerRegistration>().Single();
        await using var scope = provider.CreateAsyncScope();
        var message = new OutboxMessage(Acme, "case", null, "test.note", """{"text":"hi"}""");

        await registration.InvokeAsync(scope.ServiceProvider, message, registration.ReadPayload(message.Payload), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(registration.EventType, Is.EqualTo("test.note"));
            Assert.That(registration.HandlerType, Is.EqualTo(typeof(NoteHandler)));
            Assert.That(handler.Received, Is.EqualTo(new[] { new Note("hi") }));
        });
    }

    [TestCase("null")]
    [TestCase("[1, 2]")]
    [TestCase("not json")]
    public async Task Should_RefuseThePayload_When_ItDoesNotReadAsTheHandlersType(string payload)
    {
        await using var provider = TenancyServices.Build(customize: services => services.AddOutboxHandler<Note, NoteHandler>("test.note"));
        var registration = provider.GetServices<OutboxHandlerRegistration>().Single();

        Assert.That(() => registration.ReadPayload(payload), Throws.InstanceOf<JsonException>());
    }

    public sealed record Note(string Text);

    public sealed class NoteHandler : IOutboxHandler<Note>
    {
        private readonly List<Note> received = [];

        public IReadOnlyList<Note> Received => received;

        public Task HandleAsync(OutboxMessage message, Note payload, CancellationToken cancellationToken)
        {
            received.Add(payload);
            return Task.CompletedTask;
        }
    }
}
