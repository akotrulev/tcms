using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Testing;

namespace Tcms.IntegrationTests.Acceptance.Packs;

/// <summary>
/// The prompt of one part (spec <c>docs/specs/2026-12-20-area-packs-design.md</c>, "The prompt"; AC3, AC11 and AC14), checked by the
/// literals of <see cref="PackPromptLiterals"/>.
/// </summary>
public sealed class PromptTests : PackPromptTest
{
    [Test, Category("AC3"), Category("AC11"), Category("TP-021"), Category("TC-PACK-013")]
    public async Task Should_GiveTheCompletePrompt_When_AiIsOffAndNoEntryIsWritten()
    {
        var shop = await PackPromptCutShopAsync();

        var prompt = await MemberPacks.PromptAsync(Release, Payments, 1, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(
                PackPromptText.Missing(
                    prompt,
                    [
                        "Backend", "2.4.0", "Payments", "part 1 of 3", "Parcel", Release.ToString("D"),
                        shop.Refund, "Refund a card payment", shop.Receipt, "Email the receipt", "To test", shop.Button, "Frontend",
                    ]),
                Is.Empty,
                $"the title and the issues\n{prompt}");
            Assert.That(PackPromptText.Missing(prompt, PackPromptLiterals.Setup), Is.Empty, $"the setup\n{prompt}");
            Assert.That(
                PackPromptText.Flat(prompt),
                Does.Match(PackPromptText.InOrder(PackPromptLiterals.DefaultProcedure)),
                "the default procedure, its seven steps in order");
            Assert.That(
                PackPromptText.Missing(prompt, [.. PackPromptLiterals.ReportAndRules, PackPromptLiterals.ReleasePage(World.Project, Release)]),
                Is.Empty,
                $"report back and the fixed rules\n{prompt}");
            Assert.That(PackPromptText.Found(prompt, ["Ready to re-test", "Refund endpoint"]), Is.Empty, $"nothing failed, no task\n{prompt}");
            Assert.That(PackPromptText.Named(prompt, shop.StaffList, shop.Endpoint), Is.Empty, $"only this part's issues\n{prompt}");
        });
    }

    [Test, Category("AC11"), Category("TP-022"), Category("TC-PACK-027"), Category("TC-PACK-029")]
    public async Task Should_ListEachIssueWithItsMarksAndTheNote_When_ThePartIsOfAnArea()
    {
        var shop = await PackPromptCutShopAsync();
        await PackPromptMustTestAsync(shop.Refund, shop.StaffList);
        await MemberAssistantPacks.SaveAsync(
            Release, shop.StaffList, PackPromptBodies.Entry(PackPromptLiterals.SheetMarker, false), Cancellation);
        await MemberAssistantPacks.SaveAsync(Release, shop.Cache, PackPromptBodies.Entry("draft one", true), Cancellation);
        await MemberPacks.NoteAsync(Release, PackPromptBodies.Note(Payments, 2, PackPromptLiterals.Note), Cancellation);
        await MemberVerdicts.RecordAsync(Release, shop.Refund, VerdictBodies.Failed(PackPromptLiterals.FailedNote), Cancellation);
        await VerdictLetTimePassAsync();
        await VerdictMoveAsync(shop.Refund, IssueStatusRole.DONE);

        var first = await MemberPacks.PromptAsync(Release, Payments, 1, Cancellation);
        var second = await MemberPacks.PromptAsync(Release, Payments, 2, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(
                PackPromptText.Missing(
                    second,
                    [
                        "Backend", "2.4.0", "Payments", "part 2 of 3", "Parcel", Release.ToString("D"),
                        shop.StaffList, "Staff refund list", "To test", "must test", shop.Cache, "Cache the build in CI", "evidence only",
                        PackPromptLiterals.Note, PackPromptLiterals.ReleasePage(World.Project, Release),
                        .. PackPromptLiterals.Setup, .. PackPromptLiterals.ReportAndRules,
                    ]),
                Is.Empty,
                $"part 2\n{second}");
            Assert.That(
                PackPromptText.Flat(second),
                Does.Match(PackPromptText.InOrder(PackPromptLiterals.DefaultProcedure)),
                "part 2: the default procedure, its seven steps in order");
            Assert.That(PackPromptText.Listed(second, shop.Cache, "evidence only"), Is.True, $"listed as evidence only\n{second}");
            Assert.That(PackPromptText.Listed(second, shop.StaffList, "evidence only"), Is.False, $"not evidence only\n{second}");
            Assert.That(
                PackPromptText.Found(second, [PackPromptLiterals.SheetMarker, "Accounts", "Ready to re-test"]),
                Is.Empty,
                $"no sheet text, no other area, nothing to re-test\n{second}");
            Assert.That(
                PackPromptText.Named(second, shop.Refund, shop.Receipt, shop.Export), Is.Empty, $"only part 2's issues\n{second}");
            Assert.That(
                PackPromptText.Missing(
                    first,
                    [
                        "part 1 of 3", shop.Refund, "Refund a card payment", "Ready to re-test", "must test", PackPromptLiterals.FailedNote,
                        shop.Receipt, "Email the receipt", shop.Button, "Frontend",
                    ]),
                Is.Empty,
                $"part 1\n{first}");
            Assert.That(PackPromptText.Listed(first, shop.Refund, "re-test"), Is.True, $"listed to re-test\n{first}");
            Assert.That(PackPromptText.Listed(first, shop.Receipt, "re-test"), Is.False, $"not to re-test\n{first}");
            Assert.That(PackPromptText.Named(first, shop.StaffList, shop.Endpoint), Is.Empty, $"only part 1's issues\n{first}");
        });
    }

    [Test, Category("AC11"), Category("TP-023"), Category("TC-PACK-028")]
    public async Task Should_NameNoAreaAndCarryNoNote_When_ThePartHasNoArea()
    {
        var shop = await PackPromptCutShopAsync();
        await MemberPacks.NoteAsync(Release, PackPromptBodies.Note(Payments, 1, PackPromptLiterals.Note), Cancellation);

        var prompt = await MemberPacks.PromptAsync(Release, null, 1, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(
                PackPromptText.Missing(
                    prompt,
                    [
                        "Backend", "2.4.0", "part 1 of 1", Release.ToString("D"), shop.Sessions, "Delete stale sessions nightly",
                        "To test", PackPromptLiterals.ReleasePage(World.Project, Release), .. PackPromptLiterals.Setup,
                    ]),
                Is.Empty,
                $"the No area part\n{prompt}");
            Assert.That(
                PackPromptText.Flat(prompt),
                Does.Match(PackPromptText.InOrder(PackPromptLiterals.DefaultProcedure)),
                "the default procedure, its seven steps in order");
            Assert.That(
                PackPromptText.Found(prompt, ["Payments", "Accounts", PackPromptLiterals.Note]),
                Is.Empty,
                $"no area name, no other part's note\n{prompt}");
            Assert.That(PackPromptText.Named(prompt, shop.Refund, shop.Password), Is.Empty, $"only the No area issue\n{prompt}");
        });
    }

    [Test, Category("AC14"), Category("TP-026"), Category("TC-PACK-031")]
    public async Task Should_CarryTheTesterNoteOnItsPartAlone_Until_AMemberClearsIt()
    {
        await PackPromptCutShopAsync();

        var noted = await MemberPacks.NoteAsync(Release, PackPromptBodies.Note(Payments, 2, PackPromptLiterals.Note), Cancellation);
        var pack = await MemberPacks.PackAsync(Release, Payments, 2, Cancellation);
        var prompt = await MemberPacks.PromptAsync(Release, Payments, 2, Cancellation);
        var otherPack = await MemberPacks.PackAsync(Release, Payments, 1, Cancellation);
        var otherPrompt = await MemberPacks.PromptAsync(Release, Payments, 1, Cancellation);
        var cleared = await MemberPacks.NoteAsync(Release, PackPromptBodies.Note(Payments, 2, null), Cancellation);
        var packAfter = await MemberPacks.PackAsync(Release, Payments, 2, Cancellation);
        var promptAfter = await MemberPacks.PromptAsync(Release, Payments, 2, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(noted.Note, Is.EqualTo(PackPromptLiterals.Note), "the answer to the note");
            Assert.That(pack.Note, Is.EqualTo(PackPromptLiterals.Note), "the pack of the part");
            Assert.That(PackPromptText.Missing(prompt, [PackPromptLiterals.Note]), Is.Empty, $"the prompt of the part\n{prompt}");
            Assert.That(otherPack.Note, Is.Null, "the pack of another part");
            Assert.That(PackPromptText.Found(otherPrompt, [PackPromptLiterals.Note]), Is.Empty, $"another part's prompt\n{otherPrompt}");
            Assert.That(cleared.Note, Is.Null, "the answer to the clearing");
            Assert.That(packAfter.Note, Is.Null, "the pack after the clearing");
            Assert.That(PackPromptText.Found(promptAfter, [PackPromptLiterals.Note]), Is.Empty, $"the prompt after it\n{promptAfter}");
        });
    }
}
