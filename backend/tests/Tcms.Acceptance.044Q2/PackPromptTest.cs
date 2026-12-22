using System.Net;
using Tcms.IntegrationTests.Acceptance.Cut;
using Tcms.IntegrationTests.Acceptance.Needs;
using Tcms.IntegrationTests.Acceptance.Testing;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Packs;

/// <summary>
/// The base of Q2's tests: plan 043's <see cref="VerdictTest"/> (stack <c>Backend</c>, open release <c>2.4.0</c>) in a project called
/// <c>Parcel</c>, with the area <c>Accounts</c> beside <c>Payments</c>. The run's host has AI off.
/// </summary>
public abstract class PackPromptTest : VerdictTest
{
    protected Guid Accounts { get; private set; }

    protected PackPromptClient MemberPacks => new(Api, World.Member.Token);

    protected PackPromptClient MemberAssistantPacks => new(Api, World.MemberAssistant.Token);

    [SetUp]
    public async Task SeedTheParcelProjectAsync()
    {
        await SqlAsync("UPDATE project SET name = 'Parcel' WHERE id = @id", ("id", World.Project));
        Accounts = await Seed.FeatureValueAsync(World.Company, World.Project, null, "Accounts", "accounts", null, 3, false, Cancellation);
    }

    /// <summary>
    /// The cases' <c>R-CUT</c>: the Manager sets the area limit to 2 and cuts Backend <c>2.4.0</c> through <c>cutRelease</c>, acknowledging
    /// the need of the Frontend task. No entry and no note.
    /// </summary>
    protected async Task<PackPromptShop> PackPromptCutShopAsync()
    {
        var limit = await Api.Projects(World.Manager.Token)
            .SaveSettingsRawAsync(World.Project, CutBodies.SettingsWithLimit(2), Cancellation);
        Assert.That(limit.StatusCode, Is.EqualTo(HttpStatusCode.OK), limit.Content);
        var frontend = await Flow.StackAsync("Frontend", "3.1.0");

        var refund = await FileAsync("Story", "Refund a card payment", Payments, Customers);
        var receipt = await FileAsync("Task", "Email the receipt", Payments, Customers);
        var staffList = await FileAsync("Task", "Staff refund list", Payments, Customers);
        var cache = await FileAsync("Task", "Cache the build in CI", Payments, Customers);
        var export = await FileAsync("Task", "Export payments as CSV", Payments, Customers);
        var password = await FileAsync("Task", "Reset a password by email", Accounts, Customers);
        var sessions = await FileAsync("Task", "Delete stale sessions nightly", audience: Customers);
        var button = await FileAsync("Task", "Receipt download button", audience: Customers);
        var endpoint = await FileAsync("Sub-task", "Refund endpoint", parentKey: refund);
        foreach (var key in new[] { refund, receipt, staffList, cache, export, password, sessions, endpoint })
        {
            await InAsync(key, Backend);
            await DoneAsync(key);
        }

        await TargetingAsync(button, frontend);
        await new NeedClient(Api, World.Member.Token).AddAsync(receipt, button, Cancellation);

        var preview = await ManagerCuts.PreviewAsync(Release, Cancellation);
        var cut = CutBodies.Of(Keys(preview.Contents), [], null, null)
            .With("acknowledgedNeeds", new[] { JointBodies.Pair(receipt, button) });
        await ManagerCuts.CutAsync(Release, cut, Cancellation);
        return new PackPromptShop(refund, receipt, staffList, cache, export, password, sessions, button, endpoint);
    }

    /// <summary>The Member marks each issue must-test.</summary>
    protected async Task PackPromptMustTestAsync(params string[] keys)
    {
        foreach (var key in keys)
        {
            await Api.Issues(World.Member.Token).UpdateAsync(key, VerdictBodies.MustTest(true), Cancellation);
        }
    }

    /// <summary>An API token of the project holding the Manager role, which is no assistant's: it holds <c>project:settings</c>.</summary>
    protected async Task<string> PackPromptManagerTokenAsync()
    {
        var secret = SecretMint.ApiToken();
        await Seed.ProjectApiTokenAsync(
            World.Company, World.Manager.Id, RoleIds.Manager, World.Project, "pack-manager", secret, Cancellation);
        return secret.Secret;
    }
}
