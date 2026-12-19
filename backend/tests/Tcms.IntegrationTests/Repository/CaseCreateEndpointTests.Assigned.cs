using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Repository;

public sealed partial class CaseCreateEndpointTests
{
    [Test]
    public async Task Assigned_Should_BeDraft_When_ACaseIsCreated()
    {
        // A status an ordinary create could set is an approval its author granted themselves, which belongs to the review workflow.
        var created = await Api.Cases(lead).CreateJsonAsync(world.Banking, Payload("Fresh"), null, HttpStatusCode.Created, Cancellation);

        Assert.That(created.LifecycleStatus, Is.EqualTo(LifecycleStatus.DRAFT));
    }

    [Test]
    public async Task Assigned_Should_MakeTheCreatorTheOwner_When_ACaseIsCreated()
    {
        var created = await Api.Cases(engineer).CreateJsonAsync(world.Banking, Payload("Mine"), null, HttpStatusCode.Created, Cancellation);

        Assert.That(created.Owner!.Id, Is.EqualTo(world.Engineer));
    }

    [Test]
    public async Task Assigned_Should_RecordCreatedAtAndCreatedBy_When_ACaseIsCreated()
    {
        await Api.Cases(engineer).CreateJsonAsync(world.Banking, Payload("Attributed"), null, HttpStatusCode.Created, Cancellation);

        var rows = await CaseWrites.CasesInAsync(world.Acme, world.Banking, Cancellation);

        Assert.That(rows, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(rows[0].CreatedBy, Is.EqualTo(world.Engineer));
            Assert.That(rows[0].HasCreatedAt, Is.True);
        });
    }

    [Test]
    public async Task Assigned_Should_CarryALocationNamingTheCase_When_ACaseIsCreated()
    {
        var response = await Api.Cases(lead).CreateJsonRawAsync(world.Banking, Payload("Located"), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
        Assert.That(
            ApiClient.Header(response, "Location"),
            Is.EqualTo($"/api/v1/projects/{world.Banking:D}/cases/{ApiClient.Deserialize<TestCase>(response).Id:D}"));
    }

    [Test]
    public async Task Assigned_Should_BeReadableThroughGetWithTheSameShape_When_ACaseIsCreated()
    {
        // The create response and GET are one renderer. Two would differ by exactly the field a reader checks first.
        var created = await Api.Cases(lead).CreateJsonAsync(world.Banking, Payload("Readable"), null, HttpStatusCode.Created, Cancellation);

        var fetched = await Api.Cases(lead).GetAsync(world.Banking, created.Id, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(fetched.Key, Is.EqualTo(created.Key));
            Assert.That(fetched.Title, Is.EqualTo("Readable"));
        });
    }

    [Test]
    public async Task Assigned_Should_StoreStepsWithFreshIdsInPayloadOrder_When_ACaseIsCreated()
    {
        var created = await Api.Cases(lead).CreateJsonAsync(world.Banking, Payload("Stepped"), null, HttpStatusCode.Created, Cancellation);

        var steps = await CaseWrites.StepsOfAsync(world.Acme, created.Id, Cancellation);

        Assert.That(steps.Select(step => (step.Position, step.Action)), Is.EqualTo(new[] { (0, "Open the refund screen"), (1, "Submit") }));
    }

    [Test]
    public async Task Assigned_Should_AuditTheCreationWithTheKey_When_ACaseIsCreated()
    {
        var created = await Api.Cases(engineer).CreateJsonAsync(world.Banking, Payload("Audited"), null, HttpStatusCode.Created, Cancellation);

        var rows = await CaseWrites.AuditRowsAsync(world.Acme, Cancellation);

        Assert.That(rows, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(rows[0].Action, Is.EqualTo("case.created"));
            Assert.That(rows[0].TargetType, Is.EqualTo("test_case"));
            Assert.That(rows[0].TargetIds, Is.EqualTo(new[] { created.Id }));
            Assert.That(rows[0].ActorUserId, Is.EqualTo(world.Engineer));
            Assert.That(rows[0].ProjectId, Is.EqualTo(world.Banking));
            Assert.That(rows[0].CompanyId, Is.EqualTo(world.Acme));
            Assert.That(rows[0].Changes, Does.Contain("TC-1").And.Contain("\"versionNo\": 1"));
        });
    }

    [Test]
    public async Task Assigned_Should_StoreSteps_When_AGherkinCaseIsCreated()
    {
        // step_format is a lens over one storage (§255): a scenario that is rows is a scenario a tester can record a verdict against,
        // step by step.
        var given = CaseBody.GherkinStep(null, "GIVEN", "a captured payment").With("docString", "{\n  \"amount\": 100\n}");
        var when = CaseBody.GherkinStep(null, "WHEN", "I refund these")
            .With("dataTable", new[] { new[] { "id", "amount" }, new[] { "p-1", "100" } });
        var payload = Payload("Gherkin case")
            .With("stepFormat", "GHERKIN")
            .With("steps", new[] { given, when, CaseBody.GherkinStep(null, "THEN", "the payment reaches REFUNDED") });

        var response = await Api.Cases(lead).CreateJsonRawAsync(world.Banking, payload, null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
        var created = ApiClient.Deserialize<TestCase>(response);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await CaseWrites.StepsOfAsync(world.Acme, created.Id, Cancellation), Has.Count.EqualTo(3));
            Assert.That(created.Steps[0].Keyword, Is.EqualTo(StepKeyword.GIVEN));
            Assert.That(created.Steps[0].DocString, Does.Contain("\"amount\": 100"));
            Assert.That(created.Steps[1].DataTable![1][0], Is.EqualTo("p-1"));
            Assert.That(
                new ServedJson(response.Content!).NullNames(),
                Does.Contain("gherkinSource"),
                "a case with rows never carries the retired blob: the two would be the same procedure spelled twice, disagreeing after the first edit");
            Assert.That(DeprecatedFields.GherkinSourceOf(created), Is.Null);
        });
    }

    [Test]
    public async Task Assigned_Should_Answer400OnSteps_When_AGherkinStepHasNoKeyword()
    {
        var payload = Payload("Gherkin case")
            .With("stepFormat", "GHERKIN")
            .With("steps", new[] { CaseBody.GherkinStep(null, "GIVEN", "a captured payment"), CaseBody.Step(null, "I refund it") });

        var response = await Api.Cases(lead).CreateJsonRawAsync(world.Banking, payload, null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.FieldErrors(response, "steps"), Does.Contain("Step 2 needs a keyword."));
    }

    [Test]
    public async Task Assigned_Should_ServeImportedFromAsNull_When_NobodyImportedTheCase()
    {
        // A required contract field the server never emits is a key every consumer has to guess the absence of.
        var response = await Api.Cases(lead).CreateJsonRawAsync(world.Banking, Payload("Ordinary"), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
        Assert.That(new ServedJson(response.Content!).NullNames(), Does.Contain("importedFrom"));
    }
}
