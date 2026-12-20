using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Repository;

public sealed partial class SuiteWriteEndpointTests
{
    [Test]
    public async Task Rename_Should_ChangeTheNameAndDescription_When_ALeadRenames()
    {
        var response = await leadSuites.UpdateRawAsync(
            banking, spare, """{"name":"Renamed","description":"Now described"}""", null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var renamed = ApiClient.Deserialize<Suite>(response);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(renamed.Name, Is.EqualTo("Renamed"));
            Assert.That(renamed.Description, Is.EqualTo("Now described"));
            Assert.That(await SuiteRows.NameAsync(acme, spare, Cancellation), Is.EqualTo("Renamed"));
        });
    }

    [Test]
    public async Task Rename_Should_IgnoreAStaleParentField_When_AnOldClientStillSendsIt()
    {
        var response = await leadSuites.UpdateRawAsync(
            banking, spare, $$"""{"name":"Renamed anyway","parentId":"{{payments}}"}""", null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), "a stale client is not refused on a field the server no longer has an opinion about");
        Assert.That(await SuiteRows.NameAsync(acme, spare, Cancellation), Is.EqualTo("Renamed anyway"));
    }

    [Test]
    public async Task Rename_Should_AnswerConflictAndChangeNothing_When_IfMatchIsStale()
    {
        var current = await SuiteRows.LockVersionAsync(acme, spare, Cancellation);

        var refused = await leadSuites.UpdateRawAsync(banking, spare, SuiteInputs.Named("Overwritten"), (current + 7).ToString(), Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), refused.Content);
        Assert.That(await SuiteRows.NameAsync(acme, spare, Cancellation), Is.EqualTo("Spare"));
    }

    [Test]
    public async Task Rename_Should_AcceptTheMatchingIfMatchQuotedOrBare_When_ItIsCurrent()
    {
        var current = await SuiteRows.LockVersionAsync(acme, spare, Cancellation);
        var bare = await leadSuites.UpdateRawAsync(banking, spare, SuiteInputs.Named("Bare"), current.ToString(), Cancellation);
        var next = await SuiteRows.LockVersionAsync(acme, spare, Cancellation);

        var quoted = await leadSuites.UpdateRawAsync(banking, spare, SuiteInputs.Named("Quoted"), $"\"{next}\"", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(bare.StatusCode, Is.EqualTo(HttpStatusCode.OK), bare.Content);
            Assert.That(next, Is.Not.EqualTo(current), "the version moved, so the second call is a real second read");
            Assert.That(quoted.StatusCode, Is.EqualTo(HttpStatusCode.OK), "HTTP defines If-Match as carrying quoted entity tags");
        });
    }

    [Test]
    public async Task Rename_Should_AnswerBadRequestNotConflict_When_IfMatchCannotBeParsed()
    {
        var refused = await leadSuites.UpdateRawAsync(banking, spare, SuiteInputs.Named("Nope"), "not-a-version", Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), "a 409 would send the client into a retry that cannot succeed");
        Assert.That(ApiClient.ErrorFields(refused), Does.Contain("If-Match"));
    }

    [Test]
    public async Task Rename_Should_LastWriteWin_When_NoIfMatchIsSent()
    {
        var response = await leadSuites.UpdateRawAsync(banking, spare, SuiteInputs.Named("Importer"), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), "right for an importer with no prior read");
    }

    [Test]
    public async Task Rename_Should_WriteAnAuditRow_When_ASuiteIsRenamed()
    {
        await leadSuites.UpdateAsync(banking, spare, SuiteInputs.Named("Audited rename"), null, HttpStatusCode.OK, Cancellation);

        var audit = await SuiteRows.AuditChangesAsync(acme, Cancellation);

        Assert.That(audit, Does.ContainKey("suite.renamed"));
        Assert.That(audit["suite.renamed"], Does.Contain("Audited rename"));
    }

    [Test]
    public async Task Rename_Should_AnswerNotFound_When_TheSuiteDoesNotExist()
    {
        var response = await leadSuites.UpdateRawAsync(banking, Ids.NewId(), SuiteInputs.Named("Ghost"), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
    }

    [Test]
    public async Task Delete_Should_AnswerNoContentAndLeaveTheList_When_TheSuiteIsEmpty()
    {
        var deleted = await leadSuites.DeleteRawAsync(banking, spare, Cancellation);

        Assert.That(deleted.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), deleted.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(deleted.Content, Is.Empty);
            Assert.That(await SuiteRows.LiveSuiteIdsAsync(acme, banking, Cancellation), Does.Not.Contain(spare));
        });
    }

    [Test]
    public async Task Delete_Should_KeepTheRowWithDeletedAtSet_When_ASuiteIsDeleted()
    {
        await leadSuites.DeleteAsync(banking, spare, HttpStatusCode.NoContent, Cancellation);

        Assert.That(
            await SuiteRows.DeletedAtAsync(acme, spare, Cancellation),
            Is.Not.Null,
            "executions reference the cases beneath a suite, and a hard delete would rewrite what past runs covered");
    }

    [Test]
    public async Task Delete_Should_RefuseWithTheCountAndKeepTheCases_When_TheSuiteHoldsFiledCases()
    {
        var refused = await leadSuites.DeleteRawAsync(banking, refunds, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), refused.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(ApiClient.Deserialize<Problem>(refused).Detail, Does.Contain("2 cases"), "the count is the actionable part of a collapsed folder");
            Assert.That(await SuiteRows.LiveSuiteIdsAsync(acme, banking, Cancellation), Does.Contain(refunds), "a cascade would soft-delete somebody else's cases");
            Assert.That(await SuiteRows.LiveCaseCountAsync(acme, banking, refunds, Cancellation), Is.EqualTo(2));
        });
    }

    [Test]
    public async Task Delete_Should_TakeTheClaimAndLeaveTheCase_When_TheSuiteOnlyClaimsCases()
    {
        await Seed.CaseTagAsync(acme, refundCases[0], "claimed", Cancellation);
        await leadSuites.UpdateAsync(banking, payments, SuiteInputs.Ruled("Payments", "claimed"), null, HttpStatusCode.OK, Cancellation);

        var deleted = await leadSuites.DeleteRawAsync(banking, payments, Cancellation);

        Assert.That(deleted.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), "only the filed arm blocks a delete");
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await SuiteRows.LiveSuiteIdsAsync(acme, banking, Cancellation), Does.Not.Contain(payments));
            Assert.That(await SuiteRows.LiveCaseCountAsync(acme, banking, refunds, Cancellation), Is.EqualTo(2), "the claimed case survives the collection that claimed it");
        });
    }

    [Test]
    public async Task Delete_Should_Succeed_When_TheCasesOfARefusedSuiteAreGone()
    {
        var refused = await leadSuites.DeleteRawAsync(banking, refunds, Cancellation);
        await Seed.SoftDeleteCasesInAsync(acme, refunds, Cancellation);

        var deleted = await leadSuites.DeleteRawAsync(banking, refunds, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), refused.Content);
            Assert.That(deleted.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), "the refusal is about state, not identity");
        });
    }

    [Test]
    public async Task Delete_Should_NotCountASoftDeletedCase_When_TheFolderLooksEmptyToTheUser()
    {
        await Seed.SoftDeleteCasesInAsync(acme, refunds, Cancellation);

        var deleted = await leadSuites.DeleteRawAsync(banking, refunds, Cancellation);

        Assert.That(deleted.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), deleted.Content);
    }

    [Test]
    public async Task Delete_Should_AnswerNotFound_When_ASuiteIsDeletedTwice()
    {
        var first = await leadSuites.DeleteRawAsync(banking, spare, Cancellation);

        var second = await leadSuites.DeleteRawAsync(banking, spare, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "a second 204 would report a delete this request did not do");
        });
    }

    [Test]
    public async Task Delete_Should_LeaveTheSuiteUnrenamable_When_ItIsDeleted()
    {
        await leadSuites.DeleteAsync(banking, spare, HttpStatusCode.NoContent, Cancellation);

        var renamed = await leadSuites.UpdateRawAsync(banking, spare, SuiteInputs.Named("Zombie"), null, Cancellation);

        Assert.That(renamed.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), renamed.Content);
    }

    [Test]
    public async Task Delete_Should_AuditTheNameAndKey_When_ASuiteIsDeleted()
    {
        await leadSuites.DeleteAsync(banking, spare, HttpStatusCode.NoContent, Cancellation);

        var audit = await SuiteRows.AuditChangesAsync(acme, Cancellation);

        Assert.That(audit, Does.ContainKey("suite.deleted"));
        Assert.That(audit["suite.deleted"], Does.Contain("Spare").And.Contain("TS-3"));
    }

    [Test]
    public async Task Delete_Should_IgnoreAnotherProjectsCases_When_TheEmptinessCheckRuns()
    {
        var deleted = await leadSuites.DeleteRawAsync(mobile, mobileSpare, Cancellation);

        Assert.That(deleted.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), deleted.Content);
    }
}
