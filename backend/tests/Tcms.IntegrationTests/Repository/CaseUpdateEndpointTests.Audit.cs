using System.Net;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Repository;

public sealed partial class CaseUpdateEndpointTests
{
    [Test]
    public async Task Audit_Should_NameActorProjectAndTarget_When_AnEditSucceeds()
    {
        await Api.Cases(engineer).UpdateJsonAsync(world.Banking, Full, Edit("Renamed"), null, HttpStatusCode.OK, Cancellation);

        var rows = await CaseWrites.AuditRowsAsync(world.Acme, Cancellation);

        Assert.That(rows, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(rows[0].Action, Is.EqualTo("case.updated"));
            Assert.That(rows[0].ActorUserId, Is.EqualTo(world.Engineer));
            Assert.That(rows[0].ProjectId, Is.EqualTo(world.Banking));
            Assert.That(rows[0].TargetType, Is.EqualTo("test_case"));
            Assert.That(rows[0].TargetIds, Is.EqualTo(new[] { Full }));
            Assert.That(rows[0].CompanyId, Is.EqualTo(world.Acme));
        });
    }

    [Test]
    public async Task Audit_Should_RecordTheResultingVersionAndWhetherItWasNew_When_AnEditSucceeds()
    {
        await Api.Cases(lead).UpdateJsonAsync(world.Banking, Full, Edit("Renamed"), null, HttpStatusCode.OK, Cancellation);

        var rows = await CaseWrites.AuditRowsAsync(world.Acme, Cancellation);

        Assert.That(rows, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(rows[0].Change("versionNo"), Is.EqualTo("8"));
            Assert.That(rows[0].Change("newVersion"), Is.EqualTo("true"));
        });
    }

    [Test]
    public async Task Audit_Should_RecordANoOpSaveAndSayItWasNotNew_When_NothingChanged()
    {
        // "Ana saved this and nothing changed" is a fact about who was in the case, which is what an audit trail is for even when
        // history has nothing to add.
        var payload = Edit("Stable");
        await Api.Cases(lead).UpdateJsonAsync(world.Banking, Full, payload, null, HttpStatusCode.OK, Cancellation);
        await Api.Cases(lead).UpdateJsonAsync(world.Banking, Full, payload, null, HttpStatusCode.OK, Cancellation);

        var rows = await CaseWrites.AuditRowsAsync(world.Acme, Cancellation);

        Assert.That(rows, Has.Count.EqualTo(2));
        Assert.That(rows[0].Change("newVersion"), Is.EqualTo("false"));
    }

    [Test]
    public async Task Audit_Should_WriteNoRow_When_ASaveIsRefused()
    {
        var forbidden = await Api.Cases(viewer).UpdateJsonRawAsync(world.Banking, Full, Edit("nope"), null, Cancellation);
        var invalid = await Api.Cases(lead).UpdateJsonRawAsync(world.Banking, Full, Edit("  "), null, Cancellation);

        Assert.That(forbidden.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), forbidden.Content);
        Assert.That(invalid.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), invalid.Content);
        Assert.That(await CaseWrites.AuditRowsAsync(world.Acme, Cancellation), Is.Empty);
    }
}
