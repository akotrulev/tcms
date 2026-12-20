using System.Net;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness;

/// <summary>A case as the ingestion tests name it: its id and its display key.</summary>
public sealed record IngestionCase(Guid Id, string Key);

/// <summary>The CI credential: its row, the name the case history renders, and the secret it sends.</summary>
public sealed record CiCredential(Guid TokenId, string Name, string Secret);

/// <summary>
/// What the ingestion tests stand on (plan 028 Q5): one fresh company with <c>Banking</c> and a second project, <c>Savings</c>; a
/// lead, a member, somebody with no grant and the CI account holding Automation Service on <c>Banking</c>, with its API token; and one case for each rung of
/// the ladder. Only <see cref="Keyed"/> carries an automation key, so the later rungs are unreachable if the first answers for all.
/// </summary>
public sealed record IngestionWorld(
    Guid Company,
    Guid Banking,
    Guid Savings,
    Guid Lead,
    Guid Robot,
    Guid Member,
    Guid NoGrant,
    CiCredential Ci,
    IngestionCase Keyed,
    IngestionCase Annotated,
    IngestionCase Mapped,
    IngestionCase Stranger);

public sealed class IngestionSeeder(Seed seed, IIdGenerator ids)
{
    public const string KeyedAutomationKey = "com.acme.RefundTest#refundsInFull";

    /// <summary>The rows, then the four cases through <c>POST /cases</c> as the lead, whose session <paramref name="signIn"/> issues.</summary>
    public async Task<IngestionWorld> SeedAsync(
        ApiClient api, Func<Guid, Guid, Task<string>> signIn, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(api);
        ArgumentNullException.ThrowIfNull(signIn);
        var company = await seed.NamedCompanyAsync("Acme", cancellationToken);
        var banking = await seed.NamedProjectAsync(company, "INBANK", "Online Banking", cancellationToken);
        var savings = await seed.NamedProjectAsync(company, "INSAV", "Savings", cancellationToken);
        await seed.CompanyDefaultsAsync(company, cancellationToken);
        await seed.ProjectDefaultsAsync(company, banking, cancellationToken);

        var lead = await seed.ActiveMemberAsync(company, "in-lead", "L. Lead", cancellationToken);
        var robot = await seed.ActiveMemberAsync(company, "in-ci", "CI", cancellationToken);
        var member = await seed.ActiveMemberAsync(company, "in-member", "M. Member", cancellationToken);
        var noGrant = await seed.ActiveMemberAsync(company, "in-none", "N. Grant", cancellationToken);
        await seed.ProjectGrantAsync(company, RoleIds.Manager, lead, banking, cancellationToken);
        await seed.ProjectGrantAsync(company, RoleIds.AutomationService, robot, banking, cancellationToken);
        await seed.ProjectGrantAsync(company, RoleIds.Member, member, banking, cancellationToken); // 034: was Viewer. A Member now, who posts and reads; a refused post is NoGrant's 404.

        var secret = SecretMint.ApiToken();
        var tokenName = $"ci {ids.NewId():N}";
        var tokenId = await seed.ProjectApiTokenAsync(
            company, robot, RoleIds.AutomationService, banking, tokenName, secret, cancellationToken);

        var suite = await seed.SuiteAsync(company, banking, new SuiteRow("TS-1", 1, "Payments", "APPROVED"), cancellationToken);
        var session = await signIn(lead, company);
        var keyed = await CaseAsync(
            api,
            session,
            banking,
            CaseBody.NewCase("Refund the whole captured amount", suite)
                .With("automationStatus", "AUTOMATED")
                .With("automationKey", KeyedAutomationKey),
            cancellationToken);
        var annotated = await CaseAsync(api, session, banking, CaseBody.NewCase("Partial refund rounds correctly", suite), cancellationToken);
        var mapped = await CaseAsync(api, session, banking, CaseBody.NewCase("Refund is idempotent", suite), cancellationToken);
        var stranger = await CaseAsync(api, session, banking, CaseBody.NewCase("Nothing in any report names this", suite), cancellationToken);

        return new IngestionWorld(
            company, banking, savings, lead, robot, member, noGrant, new CiCredential(tokenId, tokenName, secret.Secret),
            keyed, annotated, mapped, stranger);
    }

    private static async Task<IngestionCase> CaseAsync(
        ApiClient api, string session, Guid projectId, CaseBody body, CancellationToken cancellationToken)
    {
        TestCase created = await api.Cases(session).CreateJsonAsync(projectId, body, null, HttpStatusCode.Created, cancellationToken);
        return new IngestionCase(created.Id, created.Key);
    }
}
