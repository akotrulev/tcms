using System.Net;
using Tcms.IntegrationTests.Acceptance.Stacks;
using Tcms.IntegrationTests.Acceptance.Testing;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.CaseMapping;

/// <summary>
/// The base of Q1's tests: plan 043's <see cref="VerdictTest"/> (the areas, stack <c>Backend</c> with its open release, the Member,
/// the Member's assistant and the CI credential), with cases seeded by SQL, issues filed through the API and suggestions written
/// through <c>suggestCases</c>.
/// </summary>
public abstract class SuggestTest : VerdictTest
{
    protected SuggestClient MemberSuggestions => SuggestionsAs(World.Member);

    protected SuggestClient AssistantSuggestions => SuggestionsAs(World.MemberAssistant);

    protected SuggestClient CiSuggestions => SuggestionsAs(World.Ci);

    protected SuggestClient SuggestionsAs(StackActor actor)
    {
        ArgumentNullException.ThrowIfNull(actor);
        return new SuggestClient(Api, actor.Token);
    }

    /// <summary>An approved case <c>TC-<paramref name="number"/></c>, of <paramref name="area"/> when there is one.</summary>
    protected static CaseRow SuggestRow(int number, string title) => new($"TC-{number}", number, title) { Lifecycle = "APPROVED" };

    protected async Task<SuggestCase> SuggestSeedCaseAsync(CaseRow row, Guid? area, Guid? projectId = null)
    {
        ArgumentNullException.ThrowIfNull(row);
        var id = await Seed.CaseAsync(World.Company, projectId ?? World.Project, row, Cancellation);
        if (area is { } value)
        {
            await Seed.CaseClassifiedAsync(World.Company, id, value, Cancellation);
        }

        return new SuggestCase(id, row.Key, row.Title);
    }

    protected async Task<SuggestShop> SuggestShopAsync() =>
        new(
        [
            await SuggestSeedCaseAsync(
                SuggestRow(1, "Refund a card payment in full") with { Objective = "Money goes back to the card", Priority = "HIGH" },
                Payments),
            await SuggestSeedCaseAsync(SuggestRow(2, "Partial refund leaves the remainder captured"), Payments),
            await SuggestSeedCaseAsync(SuggestRow(3, "Refund above 500.00 EUR needs a second approver") with { Lifecycle = "DRAFT" }, Payments),
            await SuggestSeedCaseAsync(SuggestRow(4, "Refund receipt is emailed"), Payments),
            await SuggestSeedCaseAsync(SuggestRow(5, "Export payments as CSV"), Payments),
            await SuggestSeedCaseAsync(SuggestRow(6, "Legacy voucher refund") with { Lifecycle = "DEPRECATED" }, Payments),
            await SuggestSeedCaseAsync(SuggestRow(7, "Reset a password by email"), Checkout),
            await SuggestSeedCaseAsync(SuggestRow(8, "Sign-in locks after 5 attempts"), null),
        ]);

    /// <summary>A Task in the project's backlog, of <paramref name="area"/> when there is one.</summary>
    protected Task<string> SuggestIssueAsync(string title, Guid? area) => FileAsync("Task", title, area);

    /// <summary>An issue with the members <paramref name="with"/> adds to the three a create requires.</summary>
    protected async Task<string> SuggestFileAsync(string typeName, string title, Action<CaseBody> with)
    {
        ArgumentNullException.ThrowIfNull(with);
        var issues = Api.Issues(World.Manager.Token);
        var body = IssueBodies.New(World.Project, await issues.TypeIdAsync(World.Project, typeName, Cancellation), title);
        with(body);
        return (await issues.CreateAsync(body, Cancellation)).Key;
    }

    /// <summary>The Member's assistant suggests <paramref name="cases"/> for the issue; every one is added.</summary>
    protected async Task SuggestWaitingAsync(string key, params SuggestCase[] cases)
    {
        var outcome = await AssistantSuggestions.SuggestAsync(
            key, cases.Select(item => (item.Key, $"Checks {item.Title}")).ToList(), Cancellation);
        Assert.That(outcome.Items.Select(item => item.Added), Is.EqualTo(cases.Select(_ => true)), $"arranging suggestions on {key}");
    }

    /// <summary>The id of the waiting suggestion of <paramref name="suggested"/> on the issue.</summary>
    protected async Task<Guid> SuggestIdAsync(string key, SuggestCase suggested)
    {
        ArgumentNullException.ThrowIfNull(suggested);
        var waiting = await MemberSuggestions.ListAsync(key, Cancellation);
        return waiting.Single(item => item.CaseKey == suggested.Key).Id;
    }

    /// <summary>One suggestion of <paramref name="suggested"/>, filed by the assistant and waiting; its id.</summary>
    protected async Task<Guid> SuggestOneAsync(string key, SuggestCase suggested)
    {
        await SuggestWaitingAsync(key, suggested);
        return await SuggestIdAsync(key, suggested);
    }

    /// <summary>The Member links exactly <paramref name="cases"/> by hand, through <c>putIssueTestCases</c>.</summary>
    protected async Task SuggestLinkByHandAsync(string key, params SuggestCase[] cases)
    {
        var response = await Api.Issues(World.Member.Token)
            .ReplaceTestCasesRawAsync(key, cases.Select(item => item.Id).ToList(), Cancellation);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"PUT /api/v1/issues/{key}/test-cases: {response.Content}");
    }

    protected async Task<IReadOnlyList<string>> SuggestLinkedKeysAsync(string key) =>
        (await MemberSuggestions.LinkedAsync(key, Cancellation)).Select(item => item.CaseKey).ToList();

    protected async Task<IReadOnlyList<string>> SuggestWaitingKeysAsync(string key) =>
        (await MemberSuggestions.ListAsync(key, Cancellation)).Select(item => item.CaseKey).ToList();

    /// <summary>The case was last changed <paramref name="minute"/> minutes into a fixed past day: the harness clock stands still.</summary>
    protected Task SuggestChangedAtAsync(SuggestCase changed, int minute)
    {
        ArgumentNullException.ThrowIfNull(changed);
        return SqlAsync(
            "UPDATE test_case SET updated_at = TIMESTAMPTZ '2026-02-01T00:00:00Z' + make_interval(mins => @minute) WHERE id = @id",
            ("minute", minute),
            ("id", changed.Id));
    }
}
