using Tcms.IntegrationTests.Acceptance.Board;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.PullRequests;

/// <summary>The change a cell of TD2's state tables applies to the changing pull request.</summary>
public enum GridChange
{
    Opened,
    Reopened,
    ReadyForReview,
    OpenedDraft,
    ReopenedDraft,
    ToDraft,
    Closed,
    EditedKeyOut,
    MergedDefault,
    MergedElsewhere,
}

/// <summary>What a cell's arrangement and change left: the card before and after, the release's count, and every link of the issue.</summary>
public sealed record GridOutcome(
    string Key,
    string StatusBefore,
    string StatusAfter,
    long ReleaseBefore,
    long ReleaseAfter,
    Guid? StackAfter,
    string? MergeWaiting,
    IReadOnlyList<StoredLink> Links,
    string ChangerUrl)
{
    public long ReleaseGain => ReleaseAfter - ReleaseBefore;

    public StoredLink? Changer => Links.SingleOrDefault(link => link.Url == ChangerUrl);

    public bool ChangerHeld => Changer?.MergeHeld ?? false;

    public int HeldLinks => Links.Count(link => link.MergeHeld);

    public IReadOnlyList<bool> ChangerForkFlags => Links.Where(link => link.Url == ChangerUrl).Select(link => link.FromFork).ToList();
}

/// <summary>A grid cell's code as TD2 prints it, read as the literals it stands for (GRID-RUN's "Cell codes").</summary>
public sealed record GridCell(string Status, int ReleaseGain, bool ChangerHeld, int HeldLinks, bool Completes)
{
    /// <summary>
    /// <c>=</c> unchanged · <c>→IR</c> In review · <c>→W</c> Working · <c>→D</c> Done in Main's open release · <c>held</c> unchanged with the changing merge held ·
    /// <c>=h</c> unchanged with every held merge cleared. In column H a held merge the cell does not complete stays held (TD2: "the held merge stays held").
    /// </summary>
    public static GridCell Of(string token, string statusBefore, string column)
    {
        var stays = column == "H" ? 1 : 0;
        return token switch
        {
            "=" => new GridCell(statusBefore, 0, false, stays, false),
            "→IR" => new GridCell("In review", 0, false, stays, false),
            "→W" => new GridCell("Working", 0, false, stays, false),
            "→D" => new GridCell("Done", 1, false, 0, true),
            "held" => new GridCell(statusBefore, 0, true, 1, false),
            "=h" => new GridCell(statusBefore, 0, false, 0, false),
            _ => throw new ArgumentOutOfRangeException(nameof(token), token, "No such cell code."),
        };
    }
}

/// <summary>The rows of TD2's grids, one <see cref="TestCaseData"/> per cell with its criteria, its <c>TP-</c> row and its case as categories.</summary>
public static class GridRows
{
    private static readonly string[] Columns = ["N", "O", "OF", "D", "M", "H"];

    /// <summary>
    /// Each status of <paramref name="statuses"/> with the six codes of its line of <paramref name="codes"/>, applying <paramref name="change"/>; the
    /// extra verbs of the grid's first column (<paramref name="firstColumnOnly"/>) are one more row each.
    /// </summary>
    public static IEnumerable<TestCaseData> Of(
        string grid, string[] criteria, string[] plans, string testCase, string[] statuses, string[][] codes, GridChange change, params GridChange[] firstColumnOnly)
    {
        for (var line = 0; line < statuses.Length; line++)
        {
            for (var column = 0; column < Columns.Length; column++)
            {
                yield return Row(grid, criteria, plans, testCase, statuses[line], Columns[column], codes[line][column], change);
            }

            foreach (var extra in firstColumnOnly)
            {
                yield return Row(grid, criteria, plans, testCase, statuses[line], "N", codes[line][0], extra);
            }
        }
    }

    public static TestCaseData Row(
        string grid, string[] criteria, string[] plans, string testCase, string status, string column, string code, GridChange change)
    {
        var data = new TestCaseData(status, column, code, change).SetName($"{grid} {change} · {status} × {column} → {code}");
        foreach (var criterion in criteria.Concat(plans).Append(testCase))
        {
            data.SetCategory(criterion);
        }

        return data;
    }

    /// <summary>One line of six codes repeated for a status whose cells are all the same.</summary>
    public static string[] All(string code) => [code, code, code, code, code, code];
}

/// <summary>
/// TD2's GRID-RUN on Solo: a fresh issue assigned to Milo, a second link of the column's kind, the changing pull request up to the state before the change, a
/// person putting the card in the row's status, then the change and one drain. Every move is by the product; only the person's move is by SQL.
/// </summary>
public sealed class StateGridFlow(PullRequestFlow flow)
{
    public async Task<GridOutcome> RunAsync(BoardProject solo, Hook hook, GridChange change, string statusBefore, string second, bool fork = false)
    {
        var key = await flow.TaskInAsync(solo, "To do", "Cell");
        var minute = 0;
        var changer = 1;
        var partner = 2;
        var stand = 3;
        var title = $"{key} change";
        var holderIsChanger = change is GridChange.ToDraft or GridChange.Closed or GridChange.EditedKeyOut or GridChange.MergedDefault or GridChange.MergedElsewhere;
        PullRequestPayload Forked(PullRequestPayload payload) => fork ? payload with { HeadRepository = "milo-gh/solo" } : payload;

        async Task PriorAsync()
        {
            switch (change)
            {
                case GridChange.Reopened or GridChange.ReopenedDraft:
                    await flow.DeliverAsync(hook, Forked(hook.Opened(changer, title, ++minute)));
                    await flow.DeliverAsync(hook, Forked(hook.Closed(changer, title, ++minute)));
                    break;
                case GridChange.ReadyForReview:
                    await flow.DeliverAsync(hook, Forked(hook.Draft(changer, title, ++minute)));
                    break;
                case GridChange.ToDraft or GridChange.Closed or GridChange.EditedKeyOut or GridChange.MergedDefault or GridChange.MergedElsewhere:
                    await flow.DeliverAsync(hook, Forked(hook.Opened(changer, title, ++minute)));
                    break;
                default:
                    break;
            }
        }

        async Task PartnerAsync()
        {
            switch (second)
            {
                case "O":
                    await flow.DeliverAsync(hook, hook.Opened(partner, title, ++minute));
                    break;
                case "OF":
                    await flow.DeliverAsync(hook, hook.Opened(partner, title, ++minute) with { HeadRepository = "milo-gh/solo" });
                    break;
                case "D":
                    await flow.DeliverAsync(hook, hook.Draft(partner, title, ++minute));
                    break;
                case "M":
                    await flow.DeliverAsync(hook, hook.Opened(partner, title, ++minute));
                    await flow.DeliverAsync(hook, hook.Merged(partner, title, ++minute));
                    break;
                case "H":
                    await flow.DeliverAsync(hook, hook.Opened(partner, title, ++minute));
                    await flow.DeliverAsync(hook, hook.Merged(partner, title, ++minute));
                    break;
                default:
                    break;
            }
        }

        if (second == "H" && holderIsChanger)
        {
            await PriorAsync();
            await PartnerAsync();
        }
        else
        {
            if (second == "H")
            {
                await flow.DeliverAsync(hook, hook.Opened(stand, title, ++minute));
            }

            await PartnerAsync();
            await PriorAsync();
        }

        if (statusBefore == "Done")
        {
            await flow.PersonDropsIntoReleaseAsync(solo, key, solo.Main);
        }
        else
        {
            await flow.PersonMovesAsync(solo, key, statusBefore);
            if (second == "M")
            {
                await flow.PersonTargetsAsync(key, solo.Main);
            }
        }

        var before = await flow.InReleaseAsync(solo.Main.OpenRelease);
        var payload = change switch
        {
            GridChange.Opened => hook.Opened(changer, title, ++minute),
            GridChange.Reopened => hook.Reopened(changer, title, ++minute),
            GridChange.ReadyForReview => hook.Ready(changer, title, ++minute),
            GridChange.OpenedDraft => hook.Draft(changer, title, ++minute),
            GridChange.ReopenedDraft => hook.Reopened(changer, title, ++minute) with { Draft = true },
            GridChange.ToDraft => hook.ToDraft(changer, title, ++minute),
            GridChange.Closed => hook.Closed(changer, title, ++minute),
            GridChange.EditedKeyOut => hook.Edited(changer, "no key here", ++minute),
            GridChange.MergedDefault => hook.Merged(changer, title, ++minute),
            GridChange.MergedElsewhere => hook.MergedInto("release/2", changer, title, ++minute),
            _ => throw new ArgumentOutOfRangeException(nameof(change), change, "No such change."),
        };
        await flow.DeliverAsync(hook, Forked(payload));

        var marks = await flow.MarksAsync(key);
        var issue = await flow.ReadAsync(key);
        return new GridOutcome(
            key,
            statusBefore,
            marks.StatusName,
            before,
            await flow.InReleaseAsync(solo.Main.OpenRelease),
            marks.StackId,
            issue.MergeWaiting?.ToString(),
            await flow.LinksAsync(key),
            hook.UrlOf(changer));
    }
}
