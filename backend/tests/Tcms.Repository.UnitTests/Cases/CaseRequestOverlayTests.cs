using System.Text.Json;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Repository.Cases;
using static Tcms.Repository.UnitTests.Cases.CaseEditFixtures;

namespace Tcms.Repository.UnitTests.Cases;

/// <summary>B1's leave-alone semantics in one place: what a <c>PATCH</c> did not mention is what the case already has, and an explicit null clears.</summary>
[TestFixture]
public sealed class CaseRequestOverlayTests
{
    private static readonly CaseRequest Stored = Request(StepFormat.STRUCTURED, Step(null, "Open the screen", StepOne)) with
    {
        Description = "Stored description",
        Objective = "Stored objective",
        Severity = Priority.LOW,
        AutomationKey = "stored.key",
        EstimatedDurationSec = 90,
    };

    private static (CaseRequest Sent, PatchBody Body) Patch(string json)
    {
        var body = new PatchBody(JsonDocument.Parse(json).RootElement);
        return (body.As<CaseRequest>(), body);
    }

    [Test]
    public void Should_RenameAndTouchNothingElse_When_TheBodyCarriesOnlyTheRequiredFourAndATitle()
    {
        var (sent, body) = Patch("""{"title":"Renamed","stepFormat":"STRUCTURED","priority":"HIGH","automationStatus":"MANUAL"}""");

        var merged = CaseRequest.Overlay(Stored, sent, body);

        Assert.Multiple(() =>
        {
            Assert.That(merged.Title, Is.EqualTo("Renamed"));
            Assert.That(merged.Description, Is.EqualTo("Stored description"));
            Assert.That(merged.Severity, Is.EqualTo(Priority.LOW));
            Assert.That(merged.EstimatedDurationSec, Is.EqualTo(90));
            Assert.That(merged.Steps, Is.SameAs(Stored.Steps));
        });
    }

    [Test]
    public void Should_ClearOnlyThatMember_When_TheBodyCarriesAnExplicitNull()
    {
        var (sent, body) = Patch("""{"title":"x","objective":null}""");

        var merged = CaseRequest.Overlay(Stored, sent, body);

        Assert.Multiple(() =>
        {
            Assert.That(merged.Objective, Is.Null);
            Assert.That(merged.Description, Is.EqualTo("Stored description"));
        });
    }

    [Test]
    public void Should_TakeTheRequiredFourFromTheBodyAsSent_When_OneIsAbsent()
    {
        var (sent, body) = Patch("""{"description":"d"}""");

        var merged = CaseRequest.Overlay(Stored, sent, body);

        Assert.That(new object?[] { merged.Title, merged.StepFormat, merged.Priority, merged.AutomationStatus }, Is.EqualTo(new object?[] { null, null, null, null }));
    }

    [Test]
    public void Should_ClearTheProcedure_When_StepsIsAnEmptyList()
    {
        var (sent, body) = Patch("""{"title":"x","steps":[]}""");

        Assert.That(CaseRequest.Overlay(Stored, sent, body).Steps, Is.Empty);
    }

    [Test]
    public void Should_NeverInheritTheChangeComment_When_TheStoredRequestHasOne()
    {
        var (sent, body) = Patch("""{"title":"x"}""");

        Assert.That(CaseRequest.Overlay(Stored with { ChangeComment = "last save's" }, sent, body).ChangeComment, Is.Null);
    }

    [Test]
    public void Should_PassTheFiveCollectionsThrough_When_TheBodyCarriesThem()
    {
        var (sent, body) = Patch("""{"title":"x","tags":["a"],"classificationValueIds":[],"preconditions":[],"declinedConditionIds":[]}""");

        var merged = CaseRequest.Overlay(Stored, sent, body);

        Assert.That(new[] { merged.Tags!.Count, merged.ClassificationValueIds!.Count, merged.Preconditions!.Count, merged.DeclinedConditionIds!.Count }, Is.EqualTo(new[] { 1, 0, 0, 0 }));
    }

    [Test]
    public void Should_RefuseABodyWhoseEnumMemberDoesNotExist_When_ItIsRead() =>
        Assert.Throws<MalformedBodyException>(() => Patch("""{"priority":"URGENTISSIMO"}"""));

    [Test]
    public void Should_IgnoreTheRetiredGherkinSource_When_ABodyStillCarriesIt()
    {
        var (sent, _) = Patch("""{"title":"x","gherkinSource":"Feature: old"}""");

        Assert.That(sent.Title, Is.EqualTo("x"));
    }
}
