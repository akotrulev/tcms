using Tcms.Http.Contract;
using Tcms.Tracker.Imports;

namespace Tcms.Tracker.UnitTests.Imports;

/// <summary>What <c>POST /imports</c> refuses before it records a run.</summary>
[TestFixture]
public sealed class ImportRunRulesTests
{
    private static readonly Guid Target = new("00000000-0000-7000-8000-000000000001");
    private static readonly Guid Foreign = new("00000000-0000-7000-8000-000000000002");

    private static ImportConnectionBody Connection(string? site = "https://203.0.113.7") =>
        new() { Provider = "JIRA_CLOUD", ApiToken = "secret-token", SiteUrl = site };

    private static ImportStartBody Body(
        ImportConnectionBody? connection = null,
        string? sourceProjectKey = "PROJ",
        ImportOptionsBody? options = null,
        IReadOnlyList<StatusMappingBody?>? mapping = null) =>
        new()
        {
            Connection = connection ?? Connection(),
            SourceProjectKey = sourceProjectKey,
            Options = options ?? new ImportOptionsBody(true, false),
            StatusMapping = mapping ?? [new StatusMappingBody("New", Target)],
        };

    private static IReadOnlyList<string> Refused(ImportStartBody body)
    {
        Assert.That(ImportRunRules.TryConfirm(body, out var confirmed, out var errors), Is.False);
        Assert.That(confirmed, Is.Null);
        return [.. errors.Keys];
    }

    [Test]
    public void Should_Confirm_When_EveryPartIsSent()
    {
        var accepted = ImportRunRules.TryConfirm(Body(), out var confirmed, out var errors);

        Assert.Multiple(() =>
        {
            Assert.That(accepted, Is.True);
            Assert.That(errors, Is.Empty);
            Assert.That(confirmed?.SourceProjectKey, Is.EqualTo("PROJ"));
            Assert.That(confirmed?.Options, Is.EqualTo(new ImportOptions(true, false)));
            Assert.That(confirmed?.Mapping, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public void Should_NameEveryMissingPart_When_NothingIsSent() =>
        Assert.That(
            Refused(new ImportStartBody()),
            Is.EquivalentTo(new[] { "connection", "sourceProjectKey", "options", "statusMapping" }));

    [TestCase(null)]
    [TestCase(" ")]
    public void Should_RefuseTheConnection_When_NoSiteIsNamed(string? site) =>
        Assert.That(Refused(Body(Connection(site))), Is.EqualTo(new[] { "connection" }));

    [TestCase(null, true)]
    [TestCase(true, null)]
    public void Should_RefuseTheOptions_When_OneIsNotSent(bool? labelPerSprint, bool? preserveOrder) =>
        Assert.That(
            Refused(Body(options: new ImportOptionsBody(labelPerSprint, preserveOrder))), Is.EqualTo(new[] { "options" }));

    [Test]
    public void Should_RefuseTheMapping_When_ItIsEmpty() =>
        Assert.That(Refused(Body(mapping: [])), Is.EqualTo(new[] { "statusMapping" }));

    [Test]
    public void Should_ReadANullLineAsAnEmptyOne_When_TheMappingHoldsOne()
    {
        ImportRunRules.TryConfirm(Body(mapping: [null]), out var confirmed, out _);

        Assert.That(confirmed?.Mapping, Is.EqualTo(new[] { new StatusMappingBody() }));
    }

    [Test]
    public void Should_NotPrintTheToken_When_WhatCarriesTheConnectionIsInterpolated()
    {
        ImportRunRules.TryConfirm(Body(), out var confirmed, out _);
        var dispatch = new ImportDispatch(Target, Target, Target, Target, confirmed!, default);

        Assert.That($"{dispatch} {confirmed} {Body()}", Does.Not.Contain("secret-token"));
    }

    [Test]
    public void Should_AcceptTheTargets_When_EachIsTheProjects() =>
        Assert.That(ImportRunRules.ForeignTargets([new StatusMappingBody("New", Target)], new HashSet<Guid> { Target }), Is.Null);

    [Test]
    public void Should_CountDistinctForeignTargets_When_SomeAreNotTheProjects()
    {
        var refusal = ImportRunRules.ForeignTargets(
            [new("A", Target), new("B", Foreign), new("C", Foreign), new("D", null)], new HashSet<Guid> { Target });

        Assert.That(refusal, Does.StartWith("2 of those target statuses"));
    }

    [Test]
    public void Should_FindEveryStatusMapped_When_NamesDifferOnlyByCaseAndSpace() =>
        Assert.That(ImportRunRules.Unmapped(["New", " Done "], [new(" new ", Target), new("DONE", Target)]), Is.Null);

    [Test]
    public void Should_NameTheUnmappedStatus_When_OneHasNoLine() =>
        Assert.That(
            ImportRunRules.Unmapped(["New", "Blocked"], [new("New", Target)]),
            Does.StartWith("These source statuses have no mapping: Blocked. Every one"));

    [Test]
    public void Should_NameTenAndCountTheRest_When_ManyAreUnmapped()
    {
        var refusal = ImportRunRules.Unmapped([.. Enumerable.Range(1, 13).Select(n => $"s{n}")], []);

        Assert.That(refusal, Does.Contain("s9, s10 and 3 more.").And.Not.Contain("s11"));
    }

    [Test]
    public void Should_SayBothNumbers_When_TheProjectIsOverTheCap() =>
        Assert.That(ImportRunRules.OverCap(5001, 5000), Does.Contain("5001 issues").And.Contain("at most 5000"));
}
