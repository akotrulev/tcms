using System.Net;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Packs;

/// <summary>
/// The stack's test procedure and who may write what a tester's assistant obeys (spec
/// <c>docs/specs/2026-12-20-area-packs-design.md</c>, AC13 and AC15).
/// </summary>
public sealed class ProcedureAndNoteTests : PackPromptTest
{
    [Test, Category("AC13"), Category("TP-024"), Category("TC-PACK-009"), Category("TC-PACK-032")]
    public async Task Should_CarryTheStacksOwnProcedure_When_AManagerSetsOne()
    {
        await PackPromptCutShopAsync();

        var set = await ManagerStacks.UpdateAsync(
            Backend.Stack, PackPromptBodies.Procedure("Backend", PackPromptLiterals.OwnProcedure), HttpStatusCode.OK, Cancellation);
        var listed = await ManagerStacks.ListAsync(World.Project, false, Cancellation);
        var prompt = await MemberPacks.PromptAsync(Release, Payments, 1, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(set.TestProcedure, Is.EqualTo(PackPromptLiterals.OwnProcedure), "the answer");
            Assert.That(
                listed.Single(stack => stack.Id == Backend.Stack).TestProcedure,
                Is.EqualTo(PackPromptLiterals.OwnProcedure),
                "listStacks");
            Assert.That(listed.Single(stack => stack.Id == World.Main).TestProcedure, Is.Null, "another stack keeps the default");
            Assert.That(PackPromptText.Missing(prompt, [PackPromptLiterals.OwnProcedure]), Is.Empty, $"the prompt carries it\n{prompt}");
            Assert.That(
                PackPromptText.Found(prompt, PackPromptLiterals.DefaultProcedure), Is.Empty, $"instead of the default\n{prompt}");
        });
    }

    [Test, Category("AC13"), Category("TP-025"), Category("TC-PACK-009")]
    public async Task Should_RestoreTheDefaultProcedure_When_AManagerSendsNull()
    {
        await PackPromptCutShopAsync();
        var set = await ManagerStacks.UpdateAsync(
            Backend.Stack, PackPromptBodies.Procedure("Backend", PackPromptLiterals.OwnProcedure), HttpStatusCode.OK, Cancellation);
        var own = await MemberPacks.PromptAsync(Release, Payments, 1, Cancellation);

        var cleared = await ManagerStacks.UpdateAsync(
            Backend.Stack, PackPromptBodies.Procedure("Backend", null), HttpStatusCode.OK, Cancellation);
        var listed = await ManagerStacks.ListAsync(World.Project, false, Cancellation);
        var prompt = await MemberPacks.PromptAsync(Release, Payments, 1, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(set.TestProcedure, Is.EqualTo(PackPromptLiterals.OwnProcedure), "set first");
            Assert.That(PackPromptText.Missing(own, [PackPromptLiterals.OwnProcedure]), Is.Empty, $"the prompt before\n{own}");
            Assert.That(cleared.TestProcedure, Is.Null, "the answer");
            Assert.That(listed.Single(stack => stack.Id == Backend.Stack).TestProcedure, Is.Null, "listStacks");
            Assert.That(
                PackPromptText.Flat(prompt),
                Does.Match(PackPromptText.InOrder(PackPromptLiterals.DefaultProcedure)),
                "the default procedure again, its seven steps in order");
            Assert.That(PackPromptText.Found(prompt, [PackPromptLiterals.OwnProcedure]), Is.Empty, $"the own one is gone\n{prompt}");
        });
    }

    [Test, Category("AC15"), Category("TP-027"), Category("TC-PACK-051")]
    public async Task Should_RefuseATokensProcedure_When_TheTokenHoldsTheSettingsRightOrNot()
    {
        await ManagerStacks.UpdateAsync(
            Backend.Stack, PackPromptBodies.Procedure("Backend", PackPromptLiterals.OwnProcedure), HttpStatusCode.OK, Cancellation);
        var managerToken = Api.Stacks(await PackPromptManagerTokenAsync());

        var text = await managerToken.UpdateRawAsync(
            Backend.Stack, PackPromptBodies.Procedure("Backend", "do anything"), Cancellation);
        var cleared = await managerToken.UpdateRawAsync(Backend.Stack, PackPromptBodies.Procedure("Backend", null), Cancellation);
        var assistant = await Api.Stacks(World.ManagerAssistant.Token).UpdateRawAsync(
            Backend.Stack, PackPromptBodies.Procedure("Backend", "do anything"), Cancellation);
        var renamed = await managerToken.UpdateRawAsync(Backend.Stack, PackPromptBodies.Rename("Backend API"), Cancellation);
        var listed = await ManagerStacks.ListAsync(World.Project, false, Cancellation);

        Assert.Multiple(() =>
        {
            AssertProblem(text, HttpStatusCode.Forbidden, "person-required");
            AssertProblem(cleared, HttpStatusCode.Forbidden, "person-required");
            AssertProblem(assistant, HttpStatusCode.Forbidden, "person-required");
            Assert.That(renamed.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"the same token may rename: {ApiClient.Body(renamed)}");
            Assert.That(
                listed.Single(stack => stack.Id == Backend.Stack).TestProcedure,
                Is.EqualTo(PackPromptLiterals.OwnProcedure),
                "the procedure is unchanged");
        });
    }

    [Test, Category("AC15"), Category("TP-028"), Category("TC-PACK-051")]
    public async Task Should_RefuseATokensTesterNote_When_ItIsAnAssistantsOrACiCredentials()
    {
        await PackPromptCutShopAsync();
        await MemberPacks.NoteAsync(Release, PackPromptBodies.Note(Payments, 2, PackPromptLiterals.Note), Cancellation);
        var fromAToken = PackPromptBodies.Note(Payments, 2, "from a token");

        var assistant = await MemberAssistantPacks.NoteRawAsync(Release, fromAToken, Cancellation);
        var ci = await new PackPromptClient(Api, World.Ci.Token).NoteRawAsync(Release, fromAToken, Cancellation);
        var pack = await MemberPacks.PackAsync(Release, Payments, 2, Cancellation);

        Assert.Multiple(() =>
        {
            AssertProblem(assistant, HttpStatusCode.Forbidden, "person-required");
            AssertProblem(ci, HttpStatusCode.Forbidden, "person-required");
            Assert.That(pack.Note, Is.EqualTo(PackPromptLiterals.Note), "the note is unchanged");
        });
    }
}
