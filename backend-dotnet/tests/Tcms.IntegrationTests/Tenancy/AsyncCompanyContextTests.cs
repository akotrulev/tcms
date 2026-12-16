using Tcms.IntegrationTests.Harness;
using Tcms.Tenancy;

namespace Tcms.IntegrationTests.Tenancy;

/// <summary>
/// Work that leaves the request — a child task, a job, a sweep over every company — never inherits a
/// company: it re-establishes its own from what it was handed, and one that forgets fails loudly.
/// Ported from <c>backend/src/test/java/com/tcms/tenancy/AsyncCompanyContextTest.java</c>.
/// </summary>
/// <remarks>
/// Each test runs its child work from a scope holding a <em>foreign</em> company, the condition under which
/// "inherited the caller's company" and "re-established its own" would otherwise look the same. The Java's
/// forgetful handler read zero rows; here it throws <see cref="CompanyContextMissingException"/> (plan 025 §5).
/// The Java's token-context and executor-wiring cases have no .NET subject yet: the token context is plan 2's,
/// the job scope B5's.
/// </remarks>
[TestFixture]
[Category("DotnetOnly")]
public sealed class AsyncCompanyContextTests : DotnetOnlyTest
{
    private Guid acme;
    private Guid globex;
    private Guid[] events = [];

    [SetUp]
    public async Task SeedTwoCompanies()
    {
        acme = await Seed.CompanyAsync(Cancellation);
        globex = await Seed.CompanyAsync(Cancellation);
        events = [await Seed.AuditEventAsync(acme, "acme", Cancellation), await Seed.AuditEventAsync(globex, "globex", Cancellation)];
    }

    [Test]
    public async Task Should_HoldNoCompany_When_AChildTaskOpensItsOwnScope()
    {
        var childCompany = await Scopes.InCompanyAsync(globex, _ => Task.Run(() =>
            Scopes.ReadContextAsync(_ => { }, context => context.CompanyId)));

        Assert.That(childCompany, Is.Null, $"the child inherited company {globex}");
    }

    [Test]
    public void Should_Throw_When_AChildTaskForgetsToEnterItsCompany()
    {
        Assert.ThrowsAsync<CompanyContextMissingException>(() => Scopes.InCompanyAsync(globex, _ => Task.Run(() =>
            Scopes.UnsetAsync(db => AuditEventReader.MarkersAsync(db, events)))));
    }

    [Test]
    public async Task Should_SeeOnlyTheCompanyItWasHanded_When_AChildTaskReEstablishesIt()
    {
        var childSees = await Scopes.InCompanyAsync(globex, _ => Task.Run(() =>
            Scopes.InCompanyAsync(acme, db => AuditEventReader.MarkersAsync(db, events))));

        Assert.That(childSees, Is.EqualTo(new[] { "acme" }), $"handed {acme}, run from {globex}");
    }

    [Test]
    public async Task Should_LeaveTheCallersCompanyIntact_When_AChildTaskRunsForAnother()
    {
        var callerSees = await Scopes.InCompanyAsync(globex, async db =>
        {
            await Task.Run(() => Scopes.InCompanyAsync(acme, child => AuditEventReader.MarkersAsync(child, events)));
            return await AuditEventReader.MarkersAsync(db, events);
        });

        Assert.That(callerSees, Is.EqualTo(new[] { "globex" }), "the caller after its child ran for another company");
    }

    [Test]
    public async Task Should_KeepEachCompanyApart_When_ASweepRunsEveryCompanyAtOnceFromTheInstance()
    {
        var swept = await Scopes.InInstanceAsync(_ => Task.WhenAll(
            Task.Run(() => Scopes.InCompanyAsync(acme, db => AuditEventReader.MarkersAsync(db, events))),
            Task.Run(() => Scopes.InCompanyAsync(globex, db => AuditEventReader.MarkersAsync(db, events)))));

        Assert.Multiple(() =>
        {
            Assert.That(swept[0], Is.EqualTo(new[] { "acme" }), $"company {acme}");
            Assert.That(swept[1], Is.EqualTo(new[] { "globex" }), $"company {globex}");
        });
    }
}
