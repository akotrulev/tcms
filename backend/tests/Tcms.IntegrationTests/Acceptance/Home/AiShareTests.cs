using System.Globalization;
using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Testing;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Home;

/// <summary>
/// <c>getAiShare</c> (plan 049 Q4): what one change is and who made it (AC17), per project and over the reader's projects, 30 days
/// and 12 ISO weeks, no figure per person (AC18), the baseline (AC19), nothing of a project the reader cannot open (AC13) and the
/// same answer through a token (AC25). Every expected figure is a literal of TD2's cases.
/// </summary>
public sealed class AiShareTests : ShareTest
{
    // ---- one change, and who made it ----

    [Test, Category("AC17"), Category("AC18"), Category("TP-060"), Category("TP-063")]
    public async Task Should_SplitChangesIntoAiPeopleAndAutomatic_AndRoundAHalfUp()
    {
        await PerformHalfUpDayAsync();

        var share = await (await ShareClientOfAsync(Nora)).AiShareAsync(null, Cancellation);

        var alpha = ProjectOf(share, World.Alpha);
        Assert.Multiple(() =>
        {
            Assert.That(share.Last30Days, Is.EqualTo(Counts(1, 6, 1, 13)));
            Assert.That(share.Weeks, Has.Count.EqualTo(12));
            Assert.That(WeeksOf(share.Weeks)[^1], Is.EqualTo((new DateOnly(2026, 12, 14), Counts(1, 6, 1, 13))));
            Assert.That(share.Weeks.SkipLast(1).Select(week => week.Counts), Is.All.EqualTo(NoChange));
            Assert.That(alpha.ProjectKey, Is.EqualTo("ALP"));
            Assert.That(alpha.Last30Days, Is.EqualTo(Counts(1, 6, 1, 13)));
        });
    }

    [Test, Category("AC17"), Category("TP-063")]
    public async Task Should_LandEveryKindOfActorInItsGroup()
    {
        var personal = await PersonalTokenAsync(Nora);
        var outside = await AssistantTokenAsync(Nora, World.Alpha);
        var agent = await AgentCredentialAsync();
        var ci = await CiTokenAsync(World.Alpha);
        var hook = await ConnectRepositoryAsync();
        var commented = await FileAsync(World.Milo, World.Alpha, "Commented by every credential");
        NextSecond();
        var merged = await FileAsync(World.Milo, World.Alpha, "Moved by a pull request");
        NextSecond();
        await MoveAsync(await AsAsync(World.Milo), merged, IssueStatusRole.WORKING);
        NextSecond();
        await CommentAsync(personal, commented);
        NextSecond();
        await CommentAsync(outside, commented);
        NextSecond();
        await CommentAsync(await InAppTokenAsync(Nora, World.Alpha), commented);
        NextSecond();
        await CommentAsync(agent, commented);
        NextSecond();
        await CommentAsync(ci, commented);
        NextSecond();
        await DeliverAsync(hook, hook.Opened(1, $"{merged} change", 1));
        NextSecond();
        await DeliverAsync(hook, hook.Merged(1, $"{merged} change", 2));

        var share = await (await ShareClientOfAsync(Nora)).AiShareAsync(null, Cancellation);

        Assert.That(share.Last30Days, Is.EqualTo(Counts(3, 4, 3, 30)));
    }

    [Test, Category("AC17"), Category("TP-060")]
    public async Task Should_CountCreateEditMoveCommentCutVerdictAndDeletionOnceEach()
    {
        var web = await StackAsync("Web", "2.4.0");
        var key = await FileAsync(World.Milo, World.Alpha, "Refund limit");
        NextSecond();
        await RetitleAsync(await AsAsync(World.Milo), key, "Refund limit per day");
        NextSecond();
        await MoveAsync(await AsAsync(World.Milo), key, IssueStatusRole.DONE);
        await PlaceAsync(key, web);
        NextSecond();
        await CommentAsync(await AsAsync(World.Milo), key);
        NextSecond();
        await CutAsync(web.Release);
        NextSecond();
        await new VerdictClient(Ai, await AsAsync(World.Milo))
            .RecordAsync(web.Release, key, VerdictBodies.Passed(), Cancellation);
        NextSecond();
        var doomed = await FileAsync(World.Milo, World.Alpha, "Filed by mistake");
        NextSecond();
        await DeleteAsync(await AsAsync(World.Mara), doomed);

        var share = await (await ShareClientOfAsync(Nora)).AiShareAsync(null, Cancellation);

        Assert.That(share.Last30Days, Is.EqualTo(Counts(0, 8, 0, 0)));
    }

    [Test, Category("AC17"), Category("TP-060"), Category("TP-061")]
    public async Task Should_CountOneChangePerIssueActorAndInstant_AndABulkRowOncePerIssue()
    {
        var assistant = await AssistantTokenAsync(Nora, World.Alpha);
        var milo = await AsAsync(World.Milo);
        var first = await FileAsync(World.Milo, World.Alpha, "HC-1");
        var second = await FileAsync(World.Milo, World.Alpha, "HC-2");
        var third = await FileAsync(World.Milo, World.Alpha, "HC-3");
        NextSecond();
        await RetitleAsync(milo, first, "HC-1 retitled");
        await CommentAsync(milo, first);
        NextSecond();
        await CommentAsync(milo, first);
        await CommentAsync(assistant, first);
        NextSecond();
        await CommentAsync(await AsAsync(Nora), second);
        await CommentAsync(assistant, second);
        NextSecond();
        await BulkHistoryRowAsync(World.Milo, first, second, third);

        var share = await (await ShareClientOfAsync(Nora)).AiShareAsync(null, Cancellation);

        Assert.That(share.Last30Days, Is.EqualTo(Counts(2, 9, 0, 18)));
    }

    [Test, Category("AC17"), Category("TP-062")]
    public async Task Should_NotCountARefusedCloseARefusedMoveOrAMergeLeftWaiting()
    {
        await TurnReviewToCloseOnAsync();
        var hook = await ConnectRepositoryAsync();
        var assistant = await AssistantTokenAsync(Nora, World.Alpha);
        var key = await FileAsync(World.Milo, World.Alpha, "HN-1", assignee: World.Milo, stackId: await MainStackAsync());
        At(Utc(2026, 12, 16, 9, 1));
        await CommentAsync(assistant, key);
        At(Utc(2026, 12, 16, 9, 2));
        var refusedClose = await MoveRawAsync(await AsAsync(World.Milo), key, IssueStatusRole.DONE);
        await ForbidTheMoveToReviewAsync(key);
        At(Utc(2026, 12, 16, 9, 3));
        await DeliverAsync(hook, hook.Opened(1, $"{key} change", 1));
        At(Utc(2026, 12, 16, 9, 4));
        await DeliverAsync(hook, hook.Merged(1, $"{key} change", 2));

        var share = await (await ShareClientOfAsync(Nora)).AiShareAsync(null, Cancellation);

        Expect(refusedClose, HttpStatusCode.Conflict);
        Assert.That(
            await HistoryActionsAsync(key),
            Is.SupersetOf(new[] { "issue.close_refused", "issue.move_refused", "issue.merge_waiting" }),
            "the three rows that changed nothing were written");
        Assert.That(share.Last30Days, Is.EqualTo(Counts(1, 1, 0, 50)));
    }

    // ---- per project and together ----

    [Test, Category("AC18"), Category("TP-064")]
    public async Task Should_GiveEachProjectItsOwnFigures_AndSumTheirCountsForTheTotal()
    {
        await PerformHalfUpDayAsync();
        await PerformSecondProjectDayAsync();

        var share = await (await ShareClientOfAsync(Nora)).AiShareAsync(null, Cancellation);

        var alpha = ProjectOf(share, World.Alpha);
        var beta = ProjectOf(share, World.Beta);
        Assert.Multiple(() =>
        {
            Assert.That(share.Projects, Has.Count.EqualTo(2));
            Assert.That(alpha.Last30Days, Is.EqualTo(Counts(1, 6, 1, 13)));
            Assert.That(beta.ProjectKey, Is.EqualTo("BET"));
            Assert.That(beta.Last30Days, Is.EqualTo(Counts(3, 1, 0, 75)));
            Assert.That(share.Last30Days, Is.EqualTo(Counts(4, 7, 1, 33)));
            Assert.That(WeeksOf(share.Weeks)[^1], Is.EqualTo((new DateOnly(2026, 12, 14), Counts(4, 7, 1, 33))));
        });
    }

    [Test, Category("AC18"), Category("TP-064")]
    public async Task Should_NarrowToTheNamedProject()
    {
        await PerformHalfUpDayAsync();
        await PerformSecondProjectDayAsync();

        var share = await (await ShareClientOfAsync(Nora)).AiShareAsync(World.Alpha, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(share.Projects.Select(project => project.ProjectId), Is.EqualTo(new[] { World.Alpha }));
            Assert.That(share.Last30Days, Is.EqualTo(Counts(1, 6, 1, 13)));
            Assert.That(WeeksOf(share.Weeks)[^1], Is.EqualTo((new DateOnly(2026, 12, 14), Counts(1, 6, 1, 13))));
        });
    }

    // ---- 30 days and 12 weeks ----

    [Test, Category("AC18"), Category("TP-065")]
    public async Task Should_CountOnlyThe30Times24HoursBeforeNow()
    {
        var assistant = await AssistantTokenAsync(Nora, World.Alpha);
        var key = await FileAsync(World.Milo, World.Alpha, "H30-1");
        At(Utc(2026, 12, 21, 8, 59, 59));
        await CommentAsync(assistant, key);
        At(Utc(2026, 12, 21, 9, 0, 1));
        await CommentAsync(await AsAsync(World.Milo), key);
        At(Utc(2027, 1, 20, 9));

        var share = await (await ShareClientOfAsync(Nora)).AiShareAsync(null, Cancellation);

        Assert.That(share.Last30Days, Is.EqualTo(Counts(0, 1, 0, 0)));
    }

    [Test, Category("AC18"), Category("TP-065")]
    public async Task Should_StartAWeekOnMondayAt0000Utc_OldestFirst_WithNoPercentForAnEmptyWeek()
    {
        var assistant = await AssistantTokenAsync(Nora, World.Alpha);
        var key = await FileAsync(World.Milo, World.Alpha, "HW-1");
        At(Utc(2026, 12, 20, 23, 59, 59));
        await CommentAsync(assistant, key);
        At(Utc(2026, 12, 21));
        await CommentAsync(await AsAsync(World.Milo), key);
        At(Utc(2026, 12, 23, 9));

        var share = await (await ShareClientOfAsync(Nora)).AiShareAsync(null, Cancellation);

        (DateOnly, ChangeCounts)[] weeks =
        [
            (new DateOnly(2026, 10, 5), NoChange),
            (new DateOnly(2026, 10, 12), NoChange),
            (new DateOnly(2026, 10, 19), NoChange),
            (new DateOnly(2026, 10, 26), NoChange),
            (new DateOnly(2026, 11, 2), NoChange),
            (new DateOnly(2026, 11, 9), NoChange),
            (new DateOnly(2026, 11, 16), NoChange),
            (new DateOnly(2026, 11, 23), NoChange),
            (new DateOnly(2026, 11, 30), NoChange),
            (new DateOnly(2026, 12, 7), NoChange),
            (new DateOnly(2026, 12, 14), Counts(1, 1, 0, 50)),
            (new DateOnly(2026, 12, 21), Counts(0, 1, 0, 0)),
        ];
        var alpha = ProjectOf(share, World.Alpha);
        Assert.Multiple(() =>
        {
            Assert.That(WeeksOf(share.Weeks), Is.EqualTo(weeks));
            Assert.That(WeeksOf(alpha.Weeks), Is.EqualTo(weeks));
            Assert.That(share.Last30Days, Is.EqualTo(Counts(1, 2, 0, 33)));
        });
    }

    [Test, Category("AC18"), Category("TP-065")]
    public async Task Should_DropTheTwelfthWeekBack_When_ANewWeekStarts_AcrossTheYearEnd()
    {
        await FileAsync(World.Milo, World.Alpha, "HW-1");

        At(Utc(2027, 3, 3, 9));
        var before = await (await ShareClientOfAsync(Nora)).AiShareAsync(null, Cancellation);
        At(Utc(2027, 3, 8));
        var after = await (await ShareClientOfAsync(Nora)).AiShareAsync(null, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(WeeksOf(before.Weeks)[0], Is.EqualTo((new DateOnly(2026, 12, 14), Counts(0, 1, 0, 0))));
            Assert.That(CalendarDay.On(after.Weeks[0].WeekStart), Is.EqualTo(new DateOnly(2026, 12, 21)));
            Assert.That(after.Weeks, Has.Count.EqualTo(12));
            Assert.That(after.Weeks.Select(week => week.Counts), Is.All.EqualTo(NoChange));
        });
    }

    [Test, Category("AC18"), Category("AC19"), Category("TP-065")]
    public async Task Should_GiveNoPercentForNoChange_AndZeroPercentWhenOnlyPeopleChanged()
    {
        await Seed.ProjectGrantAsync(World.Company, RoleIds.Member, Nora, World.Beta, Cancellation);
        var key = await FileAsync(World.Milo, World.Alpha, "ZP-1");
        NextSecond();
        await CommentAsync(await AsAsync(World.Milo), key);

        var share = await (await ShareClientOfAsync(Nora)).AiShareAsync(null, Cancellation);

        var people = ProjectOf(share, World.Alpha);
        var empty = ProjectOf(share, World.Beta);
        Assert.Multiple(() =>
        {
            Assert.That(people.Last30Days, Is.EqualTo(Counts(0, 2, 0, 0)));
            Assert.That(empty.Last30Days, Is.EqualTo(NoChange));
            Assert.That(empty.Weeks, Has.Count.EqualTo(12));
            Assert.That(empty.Weeks.Select(week => week.Counts), Is.All.EqualTo(NoChange));
        });
    }

    [Test, Category("AC18"), Category("TP-066")]
    public async Task Should_NameNoPersonAnywhereInTheAnswer()
    {
        await PerformHalfUpDayAsync();

        var response = await (await ShareClientOfAsync(Nora)).AiShareRawAsync(null, Cancellation);

        Expect(response, HttpStatusCode.OK);
        Assert.That(ApiClient.Deserialize<AiShare>(response).Last30Days, Is.EqualTo(Counts(1, 6, 1, 13)));
        Assert.Multiple(() =>
        {
            Assert.That(response.Content, Does.Not.Contain(World.Mara.ToString("D")));
            Assert.That(response.Content, Does.Not.Contain(World.Milo.ToString("D")));
            Assert.That(response.Content, Does.Not.Contain(Nora.ToString("D")));
            Assert.That(response.Content, Does.Not.Contain("Mara Manager"));
            Assert.That(response.Content, Does.Not.Contain("Milo Member"));
            Assert.That(response.Content, Does.Not.Contain("Nora Reader"));
        });
    }

    // ---- the baseline ----

    [Category("AC19"), Category("TP-067")]
    [TestCase("2026-12-16T09:06:00Z", 1)]
    [TestCase("2026-12-17T00:00:00Z", 2)]
    [TestCase("2027-01-14T23:59:59Z", 30)]
    public async Task Should_SayWhichOfThe30DaysItIs_AndGiveNoBaselineFigures(string now, int day)
    {
        await FileAsync(World.Milo, World.Alpha, "HB-1");
        At(DateTimeOffset.Parse(now, CultureInfo.InvariantCulture));

        var share = await (await ShareClientOfAsync(Nora)).AiShareAsync(null, Cancellation);

        Assert.That(ProjectOf(share, World.Alpha).Baseline, Is.EqualTo(new Baseline(counts: null, day: day)));
    }

    [Test, Category("AC19"), Category("TP-068")]
    public async Task Should_HoldTheFirst30DaysAsTheBaseline_AndNotMoveItWithLaterChanges()
    {
        var assistant = await AssistantTokenAsync(Nora, World.Alpha);
        var first = await FileAsync(World.Milo, World.Alpha, "HB-1");
        At(Utc(2026, 12, 16, 9, 1));
        var second = await FileAsync(World.Milo, World.Alpha, "HB-2");
        At(Utc(2026, 12, 16, 9, 2));
        await RetitleAsync(await AsAsync(World.Milo), first, "HB-1 retitled");
        At(Utc(2026, 12, 16, 9, 3));
        await CommentAsync(await AsAsync(World.Milo), first);
        At(Utc(2026, 12, 16, 9, 4));
        await MoveAsync(await AsAsync(World.Milo), second, IssueStatusRole.WORKING);
        At(Utc(2026, 12, 16, 9, 5));
        await CommentAsync(assistant, first);
        At(Utc(2026, 12, 16, 9, 6));
        await CommentAsync(assistant, first);
        At(Utc(2027, 1, 14, 23, 59, 59));
        await RetitleAsync(assistant, first, "HB-1 again");
        At(Utc(2027, 1, 15));
        await CommentAsync(assistant, first);
        At(Utc(2027, 1, 15, 0, 0, 1));
        var measured = await (await ShareClientOfAsync(Nora)).AiShareAsync(null, Cancellation);
        At(Utc(2027, 1, 15, 0, 0, 2));
        await CommentAsync(assistant, first);
        At(Utc(2027, 1, 15, 0, 0, 3));
        await CommentAsync(assistant, first);

        var later = await (await ShareClientOfAsync(Nora)).AiShareAsync(null, Cancellation);

        var baseline = new Baseline(counts: Counts(3, 5, 0, 38), day: null);
        Assert.Multiple(() =>
        {
            Assert.That(ProjectOf(measured, World.Alpha).Baseline, Is.EqualTo(baseline));
            Assert.That(measured.Last30Days, Is.EqualTo(Counts(4, 5, 0, 44)));
            Assert.That(ProjectOf(later, World.Alpha).Baseline, Is.EqualTo(baseline));
            Assert.That(later.Last30Days, Is.EqualTo(Counts(6, 5, 0, 55)));
        });
    }

    [Test, Category("AC19"), Category("TP-069")]
    public async Task Should_GiveNoBaselinePercent_When_TheFirst30DaysHeldNoChange()
    {
        await FileAsync(World.Milo, World.Alpha, "HE-1");
        await MeasureFromAsync(World.Alpha, new DateOnly(2026, 12, 17));

        At(Utc(2027, 1, 15, 12));
        var lastDay = await (await ShareClientOfAsync(Nora)).AiShareAsync(null, Cancellation);
        At(Utc(2027, 1, 16));
        var over = await (await ShareClientOfAsync(Nora)).AiShareAsync(null, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(ProjectOf(lastDay, World.Alpha).Baseline, Is.EqualTo(new Baseline(counts: null, day: 30)));
            Assert.That(ProjectOf(over, World.Alpha).Baseline, Is.EqualTo(new Baseline(counts: NoChange, day: null)));
        });
    }

    // ---- what the reader may not see ----

    [Test, Category("AC13"), Category("TP-070")]
    public async Task Should_CountNothingOfAnUngrantedArchivedOrForeignProject()
    {
        var archived = await Seed.TrackerProjectAsync(World.Company, "ARC", "Archived Payments", Cancellation);
        await Seed.ProjectGrantAsync(World.Company, RoleIds.Manager, World.Mara, archived, Cancellation);
        await Seed.ProjectGrantAsync(World.Company, RoleIds.Member, Nora, archived, Cancellation);
        await MeasureFromAsync(archived, FirstDayMeasured);
        await MeasureFromAsync(World.UmbraProject, FirstDayMeasured);
        await FileAsync(World.Milo, World.Alpha, "Alpha one");
        await FileAsync(World.Milo, World.Alpha, "Alpha two");
        await FileAsync(ManagerOf(World.Beta), World.Beta, "Beta one");
        await FileAsync(World.Mara, archived, "Archived one");
        await FileAsync(ManagerOf(World.UmbraProject), World.UmbraProject, "Umbra one");
        await ArchiveProjectAsync(archived);
        var shareClient = await ShareClientOfAsync(Nora);

        var share = await shareClient.AiShareAsync(null, Cancellation);
        var ungranted = await shareClient.AiShareRawAsync(World.Beta, Cancellation);
        var gone = await shareClient.AiShareRawAsync(archived, Cancellation);
        var foreign = await shareClient.AiShareRawAsync(World.UmbraProject, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(share.Projects.Select(project => project.ProjectId), Is.EqualTo(new[] { World.Alpha }));
            Assert.That(share.Last30Days, Is.EqualTo(Counts(0, 2, 0, 0)));
            Assert.That(WeeksOf(share.Weeks)[^1], Is.EqualTo((new DateOnly(2026, 12, 14), Counts(0, 2, 0, 0))));
        });
        Expect(ungranted, HttpStatusCode.NotFound);
        Expect(gone, HttpStatusCode.NotFound);
        Expect(foreign, HttpStatusCode.NotFound);
    }

    [Test, Category("AC13"), Category("TP-070")]
    public async Task Should_GiveNoProjectAndNoFigure_When_TheReaderHoldsNoProject()
    {
        await FileAsync(World.Milo, World.Alpha, "Alpha one");

        var share = await (await ShareClientOfAsync(World.Nina)).AiShareAsync(null, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(share.Projects, Is.Empty);
            Assert.That(share.Last30Days, Is.EqualTo(NoChange));
            Assert.That(share.Weeks, Has.Count.EqualTo(12));
            Assert.That(share.Weeks.Select(week => week.Counts), Is.All.EqualTo(NoChange));
        });
    }

    // ---- through a token ----

    [Test, Category("AC25"), Category("TP-071")]
    public async Task Should_ReadThroughATokenWhatItsPersonReads_AndNothingOnceTheProjectIsArchived()
    {
        await PerformHalfUpDayAsync();
        var bySession = await ShareClientOfAsync(Nora);
        var byAssistant = new ShareClient(Ai, await AssistantTokenAsync(Nora, World.Alpha));
        var byPersonalToken = new ShareClient(Ai, await PersonalTokenAsync(Nora));

        var person = await bySession.AiShareRawAsync(null, Cancellation);
        var assistant = await byAssistant.AiShareRawAsync(null, Cancellation);
        var shell = await byPersonalToken.AiShareRawAsync(null, Cancellation);
        await ArchiveProjectAsync(World.Alpha);
        var afterwards = await byAssistant.AiShareAsync(null, Cancellation);

        Expect(person, HttpStatusCode.OK);
        Expect(assistant, HttpStatusCode.OK);
        Expect(shell, HttpStatusCode.OK);
        Assert.That(
            ApiClient.Deserialize<AiShare>(person).Last30Days, Is.EqualTo(Counts(1, 6, 1, 13)), "the person's read is not empty");
        Assert.Multiple(() =>
        {
            Assert.That(assistant.Content, Is.EqualTo(person.Content));
            Assert.That(shell.Content, Is.EqualTo(person.Content));
            Assert.That(afterwards.Projects, Is.Empty);
            Assert.That(afterwards.Last30Days, Is.EqualTo(NoChange));
        });
    }

    [Test, Category("AC25"), Category("TP-071")]
    public async Task Should_AnswerUnauthorized_When_TheShareIsAskedWithNoCredential()
    {
        var response = await new ShareClient(Ai, string.Empty).AiShareRawAsync(null, Cancellation);

        Expect(response, HttpStatusCode.Unauthorized);
    }
}
