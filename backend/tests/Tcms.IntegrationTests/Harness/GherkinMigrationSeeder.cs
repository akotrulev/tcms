using Tcms.Http;

namespace Tcms.IntegrationTests.Harness;

/// <summary>Writes a <see cref="GherkinMigrationWorld"/> as <c>tcms_owner</c>, with the Java test's literals.</summary>
public sealed class GherkinMigrationSeeder(Seed seed, IIdGenerator ids)
{
    public const string TemplateBlob = """
        Feature: The ledger
          Scenario: A refund lands on the ledger
            Given a captured payment of 100 EUR
            When I refund it
            Then the ledger shows a credit

        """;

    public const string BackgroundBlob = """
        Feature: The ledger
          Background:
            Given the operator is signed in
            And the ledger is open
          Scenario: A second refund is refused
            When I refund it twice
            Then the second attempt is refused

        """;

    public const string OutlineBlob = """
        Feature: The ledger
          Scenario Outline: Refunds of several sizes
            Given a captured payment of <amount>
            Then the ledger shows a credit

            Examples:
              | amount |
              | 100    |

        """;

    public const string UnparsableBlob = """
        Feature: The ledger
          Scenario: A refund
            Given a captured payment
          Background:
            Given this cannot follow a scenario

        """;

    public async Task<GherkinMigrationWorld> SeedAsync(CancellationToken cancellationToken)
    {
        var run = ids.NewId().ToString("N");
        var acmeSlug = $"mgs-acme-{run}";
        var actorEmail = $"ops@{acmeSlug}.test";
        var strangerEmail = $"stranger@mgs-elsewhere-{run}.test";
        var inviteeEmail = $"invitee@{acmeSlug}.test";

        var acme = await seed.BareCompanyAsync(acmeSlug, cancellationToken);
        var umbra = await seed.BareCompanyAsync($"mgs-umbra-{run}", cancellationToken);
        var actor = await seed.AccountAsync(actorEmail, "O. Perator", null, cancellationToken);
        await seed.AccountAsync(strangerEmail, "S. Tranger", null, cancellationToken);
        var invitee = await seed.AccountAsync(inviteeEmail, "I. Nvitee", null, cancellationToken);

        var ledger = await seed.ProjectAsync(acme, "MGSL", cancellationToken);
        var mobile = await seed.ProjectAsync(acme, "MGSM", cancellationToken);
        var umbraWeb = await seed.ProjectAsync(umbra, "MGSU", cancellationToken);
        await seed.MembershipAsync(acme, actor, "O. Perator", MembershipState.Active, cancellationToken);
        await seed.MembershipAsync(acme, invitee, "I. Nvitee", MembershipState.Invited, cancellationToken);
        await seed.ProjectGrantAsync(acme, RoleIds.TestEngineer, actor, ledger, cancellationToken);

        var refunds = await seed.SuiteAsync(acme, ledger, new SuiteRow("MGSL-S1", 1, "Refunds", "DRAFT"), cancellationToken);
        var payments = await seed.SuiteAsync(acme, mobile, new SuiteRow("MGSM-S1", 2, "Payments", "DRAFT"), cancellationToken);
        var umbraSuite = await seed.SuiteAsync(umbra, umbraWeb, new SuiteRow("MGSU-S1", 1, "Umbra", "DRAFT"), cancellationToken);

        var template = await seed.CaseAsync(
            acme, ledger, Blob("MGSL-1", 1, "A refund lands on the ledger", refunds, TemplateBlob), cancellationToken);
        var withBackground = await seed.CaseAsync(
            acme, ledger, Blob("MGSL-2", 2, "Refunding the same payment twice", refunds, BackgroundBlob), cancellationToken);
        var outline = await seed.CaseAsync(
            acme, ledger, Blob("MGSL-3", 3, "Refunds of several sizes", refunds, OutlineBlob), cancellationToken);
        var unparsable = await seed.CaseAsync(
            acme, ledger, Blob("MGSL-4", 4, "Something somebody pasted", refunds, UnparsableBlob), cancellationToken);
        var already = await seed.CaseAsync(
            acme, ledger, Blob("MGSL-5", 5, "Already migrated", refunds, TemplateBlob), cancellationToken);
        await seed.CaseStepAsync(acme, already, new StepRow(0, "GIVEN", "a step somebody already wrote"), cancellationToken);
        await seed.CaseAsync(
            acme, ledger, new CaseRow("MGSL-6", 6, "Numbered steps") { SuiteId = refunds }, cancellationToken);
        var unseen = await seed.CaseAsync(
            acme, mobile, Blob("MGSM-1", 7, "In a project the actor holds no grant on", payments, TemplateBlob), cancellationToken);
        var foreign = await seed.CaseAsync(
            umbra, umbraWeb, Blob("MGSU-1", 1, "Another client's case", umbraSuite, TemplateBlob), cancellationToken);

        return new GherkinMigrationWorld
        {
            Acme = acme,
            AcmeSlug = acmeSlug,
            Umbra = umbra,
            Actor = actor,
            ActorEmail = actorEmail,
            StrangerEmail = strangerEmail,
            InviteeEmail = inviteeEmail,
            Template = template,
            WithBackground = withBackground,
            Outline = outline,
            Unparsable = unparsable,
            AlreadyMigrated = already,
            Unseen = unseen,
            Foreign = foreign,
        };
    }

    private static CaseRow Blob(string key, long keySeq, string title, Guid suite, string source) =>
        new(key, keySeq, title) { SuiteId = suite, StepFormat = "GHERKIN", GherkinSource = source };
}
