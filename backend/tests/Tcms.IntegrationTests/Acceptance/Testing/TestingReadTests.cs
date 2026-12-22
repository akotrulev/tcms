using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Cut;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Testing;

/// <summary>
/// The testing figures a cut release serves (spec <c>docs/specs/2026-12-20-test-and-close-a-release-design.md</c>, AC8, AC10 and
/// AC20's counts); the literals are the cases' W-2, W-3 and W-4. No response holds counts per audience or area, so each row is
/// asserted with its area and audience (test plan OQ6).
/// </summary>
public sealed class TestingReadTests : ReadTest
{
    [Test, Category("AC8"), Category("TP-036")]
    public async Task Should_CountEveryStateAndNameWhatStillBlocks_When_TheReleaseIsPartlyTested()
    {
        var shop = await ReadShopAsync();
        var release = shop.Backend.Release;
        var tester = VerdictsOn(release);
        await tester.PassAsync(shop[1]);
        await tester.FailAsync(shop[2], "Receipt total is wrong");
        await tester.PassAsync(shop[3], "API_ONLY");
        await tester.FailAsync(shop[4], "Reset link is dead", "API_ONLY");
        await LetAMinutePassAsync(shop[4]);
        await MoveAsync(shop[4], "Done");
        await tester.NotTestedAsync(shop[5], "No test account");
        await tester.PassAsync(shop[8]);
        await MarkMustTestAsync(shop[2]);
        await MarkMustTestAsync(shop[7]);

        var read = await ContentsAsync(release);
        await MemberIssues.UpdateAsync(shop[2], new CaseBody().With("areaId", Accounts), Cancellation);
        var corrected = await ContentsAsync(release);

        Assert.Multiple(() =>
        {
            Assert.That(ReadCounts.Of(read.Testing), Is.EqualTo((3, 1, 1, 1, 2)), "passed, failed, retest, not tested, to test");
            Assert.That(read.Testing.MustTestBlocking, Is.EqualTo(shop.Of(2, 5)), "must-test keys that stop the close");
            Assert.That(
                RowsOf(read, shop.Of(1, 2, 3, 4, 5, 8, 9, 10)),
                Is.EqualTo(new (string, IssueTestState, Guid?, Guid?)[]
                {
                    (shop[1], IssueTestState.PASSED, Payments, Customers),
                    (shop[2], IssueTestState.FAILED, Payments, Customers),
                    (shop[3], IssueTestState.PASSED, Payments, Operators),
                    (shop[4], IssueTestState.RETEST, Accounts, Customers),
                    (shop[5], IssueTestState.NOT_TESTED, Accounts, Customers),
                    (shop[8], IssueTestState.PASSED, null, null),
                    (shop[9], IssueTestState.TO_TEST, Accounts, Operators),
                    (shop[10], IssueTestState.TO_TEST, Accounts, Operators),
                }),
                "each row's state with its area and audience");
            Assert.That(
                (StateOf(read, Payments), StateOf(read, Accounts), StateOf(read, null)),
                Is.EqualTo((AreaTestState.TESTED, AreaTestState.IN_TEST, AreaTestState.TESTED)),
                "two of the three areas are tested");
            Assert.That(ReadCounts.Of(corrected.Testing), Is.EqualTo((3, 1, 1, 1, 2)), "totals after STK-2's area was corrected");
            Assert.That(
                RowsOf(corrected, shop[2]),
                Is.EqualTo(new (string, IssueTestState, Guid?, Guid?)[] { (shop[2], IssueTestState.FAILED, Accounts, Customers) }),
                "the result moved with the issue");
            Assert.That(
                (StateOf(corrected, Payments), StateOf(corrected, Accounts)),
                Is.EqualTo((AreaTestState.TESTED, AreaTestState.IN_TEST)),
                "Payments and Accounts after the correction");
        });
    }

    [Test, Category("AC10"), Category("TP-037")]
    public async Task Should_ReadToDoInTestOrTested_When_AnAreaIsStartedRecordedReTestedAndCleared()
    {
        var shop = await ReadShopAsync();
        var release = shop.Backend.Release;
        var tester = VerdictsOn(release);

        var untouched = await ReadAreasAsync(release);
        await StartTestingAsync(release, Accounts);
        var accountsStarted = await ReadAreasAsync(release);
        await tester.PassAsync(shop[1]);
        var oneVerdict = await ReadAreasAsync(release);
        await tester.ClearAsync(shop[1]);
        var clearedNeverStarted = await ReadAreasAsync(release);
        await tester.PassAsync(shop[4]);
        await tester.ClearAsync(shop[4]);
        var clearedButStarted = await ReadAreasAsync(release);
        await tester.PassAsync(shop[1]);
        await tester.FailAsync(shop[2], "Receipt total is wrong");
        await tester.NotTestedAsync(shop[3], "No test account");
        var everyIssueAnswered = await ReadAreasAsync(release);
        await LetAMinutePassAsync(shop[2]);
        await MoveAsync(shop[2], "Done");
        var readyToReTest = await ReadAreasAsync(release);
        await tester.FailAsync(shop[8], "Cleanup left rows");
        var onlyIssueFailed = await ReadAreasAsync(release);
        await MemberAreas.MovePartAsync(release, shop[9], 2, Cancellation);
        await MemberAreas.MovePartAsync(release, shop[10], 2, Cancellation);
        await tester.PassAsync(shop[4]);
        await tester.PassAsync(shop[5]);
        var split = await ContentsAsync(release);

        Assert.Multiple(() =>
        {
            Assert.That(
                untouched, Is.EqualTo((AreaTestState.TO_DO, AreaTestState.TO_DO, AreaTestState.TO_DO)), "nothing done yet");
            Assert.That(
                accountsStarted,
                Is.EqualTo((AreaTestState.TO_DO, AreaTestState.IN_TEST, AreaTestState.TO_DO)),
                "Accounts started only");
            Assert.That(
                oneVerdict,
                Is.EqualTo((AreaTestState.IN_TEST, AreaTestState.IN_TEST, AreaTestState.TO_DO)),
                "one verdict in Payments, which nobody started");
            Assert.That(
                clearedNeverStarted,
                Is.EqualTo((AreaTestState.TO_DO, AreaTestState.IN_TEST, AreaTestState.TO_DO)),
                "Payments' only verdict cleared, never started");
            Assert.That(
                clearedButStarted,
                Is.EqualTo((AreaTestState.TO_DO, AreaTestState.IN_TEST, AreaTestState.TO_DO)),
                "Accounts' only verdict cleared, but started");
            Assert.That(
                everyIssueAnswered,
                Is.EqualTo((AreaTestState.TESTED, AreaTestState.IN_TEST, AreaTestState.TO_DO)),
                "Payments passed, failed and not tested");
            Assert.That(
                readyToReTest,
                Is.EqualTo((AreaTestState.IN_TEST, AreaTestState.IN_TEST, AreaTestState.TO_DO)),
                "STK-2 is ready to re-test");
            Assert.That(
                onlyIssueFailed,
                Is.EqualTo((AreaTestState.IN_TEST, AreaTestState.IN_TEST, AreaTestState.TESTED)),
                "No area's one issue failed");
            Assert.That(
                (StateOf(split, Accounts, 1), StateOf(split, Accounts, 2)),
                Is.EqualTo((AreaTestState.TESTED, AreaTestState.TO_DO)),
                "Accounts parts 1 and 2");
        });
    }

    [Test, Category("AC20"), Category("TP-038")]
    public async Task Should_CountPassedFailedAndLeftOnTheListAndTheRelease_When_ItIsCutButNotWhileOpen()
    {
        var shop = await ReadShopAsync();
        var release = shop.Backend.Release;
        var tester = VerdictsOn(release);
        await tester.PassAsync(shop[1]);
        await tester.FailAsync(shop[2], "Receipt total is wrong");
        await tester.PassAsync(shop[3]);
        await tester.PassAsync(shop[4]);
        await tester.PassAsync(shop[5]);
        await tester.PassAsync(shop[8]);

        var listed = await MemberReleases.ListAsync(World.Project, Cancellation);
        var cut = await MemberReleases.GetAsync(release, Cancellation);
        var open = await MemberReleases.GetAsync(shop.NextReleaseId, Cancellation);
        var cutRow = listed.Single(row => row.Id == release);
        var openRow = listed.Single(row => row.Id == shop.NextReleaseId);

        Assert.Multiple(() =>
        {
            Assert.That(ReadCounts.Of(cutRow.Testing), Is.EqualTo((5, 1, 0, 0, 2)), "listReleases, the cut 2.4.0");
            Assert.That(cutRow.Testing?.MustTestBlocking, Is.Empty, "listReleases, nothing is must-test");
            Assert.That(ReadCounts.Of(cut.Testing), Is.EqualTo((5, 1, 0, 0, 2)), "getRelease, the cut 2.4.0");
            Assert.That(cut.Testing?.MustTestBlocking, Is.Empty, "getRelease, nothing is must-test");
            Assert.That(openRow.Testing, Is.Null, "listReleases, the open 2.5.0");
            Assert.That(open.Testing, Is.Null, "getRelease, the open 2.5.0");
        });
    }
}
