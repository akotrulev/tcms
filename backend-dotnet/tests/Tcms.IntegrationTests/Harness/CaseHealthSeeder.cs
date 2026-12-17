using System.Text.Json;
using Tcms.Http;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The fixture of Java's <c>CaseHealthRecomputeTest</c> as rows (plan 027 Q7): about seventy cases in Acme and three in Umbra, each crossed with the one thing
/// that decides one signal, so each is exercised alone (§117's ladder rule) — the execution pair, the automation-drift pair, stale approval, condition
/// drift, the documentation-link mirror and its two signals, the owner check and the completeness check — written past the API as SQL.
/// </summary>
/// <remarks>
/// <para>Every row of one company goes through one <see cref="CompanyTransaction"/> as <c>tcms_owner</c> with the company set, so the policy's own
/// <c>USING</c> clause is the insert check. The Java reused its two companies and deleted their rows before each test; this writes two new ones, so a test
/// that mutates its world (a withdrawn link, a re-invited colleague) leaves nothing for the next.</para>
/// <para>Offsets are from the target's clock, as the service's windows are: ten days is inside both the 14-day and the 90-day window and 120 days outside
/// both, and nothing lands between 14 and 90. The host's clock is fixed at a date before the machine's, so a fixture dated from the machine's would drift
/// across a window as the calendar moves.</para>
/// </remarks>
public sealed class CaseHealthSeeder(Seed seed, string ownerConnectionString, IIdGenerator ids)
{
    private static readonly TimeSpan WellInside = TimeSpan.FromDays(10);
    private static readonly TimeSpan WellOutside = TimeSpan.FromDays(120);

    private static readonly string[] StandardUser = ["Open /login", "Sign in as qa@acme.test"];
    private static readonly string[] AdminUser = ["Open /login", "Sign in as admin@acme.test"];

    /// <summary>The text of the block every excerpt assertion reads: over the 160-character bound, with a newline in it.</summary>
    public const string LongStatement =
        "The system shall decline a refund when the original capture is older than one hundred "
        + "and eighty days,\nand shall record the decline reason against the payment "
        + "for the finance team to audit later.";

    public async Task<CaseHealthWorld> SeedAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var acme = await seed.NamedCompanyAsync("Acme", cancellationToken);
        var umbra = await seed.NamedCompanyAsync("Umbra", cancellationToken);
        var acmeProject = await seed.NamedProjectAsync(acme, "CEHAC", "Acme Product", cancellationToken);
        var otherProject = await seed.NamedProjectAsync(acme, "CEHAC2", "Acme Other", cancellationToken);
        var umbraProject = await seed.NamedProjectAsync(umbra, "CEHUM", "Umbra Product", cancellationToken);

        var cases = new Dictionary<string, Guid>();
        var acmeSuite = ids.NewId();
        var umbraSuite = ids.NewId();
        var specBlock = ids.NewId();
        var longBlock = ids.NewId();
        var emptyBlock = ids.NewId();
        var movedBlock = ids.NewId();
        var linkedLink = ids.NewId();
        var gitLink = ids.NewId();
        var urlLink = ids.NewId();
        var lateLink = ids.NewId();
        var people = new Dictionary<string, Guid>
        {
            ["colleague"] = ids.NewId(),
            ["deactivated"] = ids.NewId(),
            ["invitee"] = ids.NewId(),
            ["stranger"] = ids.NewId(),
            ["contractor"] = ids.NewId(),
        };

        await using (var acmeRows = await CompanyTransaction.BeginAsync(ownerConnectionString, acme, cancellationToken))
        {
            await WriteAcmeAsync(
                acmeRows, acme, acmeProject, otherProject, acmeSuite, cases, people, now, cancellationToken,
                new DocIds(specBlock, longBlock, emptyBlock, movedBlock, linkedLink, gitLink, urlLink));
            await acmeRows.CommitAsync(cancellationToken);
        }

        await using (var umbraRows = await CompanyTransaction.BeginAsync(ownerConnectionString, umbra, cancellationToken))
        {
            await WriteUmbraAsync(umbraRows, umbra, umbraProject, umbraSuite, cases, people["contractor"], now, cancellationToken);
            await umbraRows.CommitAsync(cancellationToken);
        }

        return new CaseHealthWorld(
            acme, umbra, acmeProject, umbraProject, acmeSuite, specBlock, longBlock, emptyBlock, movedBlock, linkedLink, gitLink, urlLink,
            lateLink, people["contractor"], now, cases);
    }

    private async Task WriteAcmeAsync(
        CompanyTransaction rows,
        Guid acme,
        Guid project,
        Guid otherProject,
        Guid suite,
        Dictionary<string, Guid> cases,
        Dictionary<string, Guid> people,
        DateTimeOffset now,
        CancellationToken ct,
        DocIds docs)
    {
        await ProjectDefaultsAsync(rows, acme, project, ct);
        await SuiteAsync(rows, suite, acme, project, ct);

        async Task<Guid> Plain(string marker, string key, long seq, bool deleted, string automation)
        {
            var id = cases[marker] = ids.NewId();
            await CaseAsync(rows, id, acme, project, suite, key, seq, deleted, automation, ct);
            return id;
        }

        async Task<Guid> Authored(string marker, string key, long seq, string lifecycle, int version)
        {
            var id = cases[marker] = ids.NewId();
            await AuthoredCaseAsync(rows, id, acme, project, suite, key, seq, lifecycle, version, ct);
            return id;
        }

        await Plain("never", "TC-1", 1, false, "MANUAL");
        var planned = await Plain("planned", "TC-2", 2, false, "MANUAL");
        var recent = await Plain("recent", "TC-3", 3, false, "MANUAL");
        var ancient = await Plain("ancient", "TC-4", 4, false, "MANUAL");
        var revisited = await Plain("revisited", "TC-5", 5, false, "MANUAL");
        await Plain("removed", "TC-6", 6, true, "MANUAL");
        var inARelease = await Plain("inARelease", "TC-28", 28, false, "MANUAL");

        var ciStopped = await Plain("ciStopped", "TC-7", 7, false, "AUTOMATED");
        var ciReporting = await Plain("ciReporting", "TC-8", 8, false, "AUTOMATED");
        var ciByHand = await Plain("ciStoppedRunByHand", "TC-9", 9, false, "AUTOMATED");
        var ciNever = await Plain("ciNeverReported", "TC-10", 10, false, "AUTOMATED");
        var undeclared = await Plain("undeclared", "TC-11", 11, false, "MANUAL");
        var lapsed = await Plain("undeclaredLapsed", "TC-12", 12, false, "MANUAL");
        var impossible = await Plain("undeclaredImpossible", "TC-13", 13, false, "NOT_AUTOMATABLE");

        // stale approval
        var approvedThenEdited = await Authored("approvedThenEdited", "TC-14", 14, "APPROVED", 3);
        await ReviewAsync(rows, acme, project, approvedThenEdited, 1, "APPROVED", ct);
        var untouched = await Authored("approvedAndUntouched", "TC-15", 15, "APPROVED", 2);
        await ReviewAsync(rows, acme, project, untouched, 2, "APPROVED", ct);
        await Authored("approvedWithoutAReview", "TC-16", 16, "APPROVED", 4);
        var demoted = await Authored("demotedAfterApproval", "TC-17", 17, "DRAFT", 3);
        await ReviewAsync(rows, acme, project, demoted, 1, "APPROVED", ct);
        var rejected = await Authored("rejectedAtAnOldVersion", "TC-18", 18, "APPROVED", 3);
        await ReviewAsync(rows, acme, project, rejected, 1, "REJECTED", ct);
        var twice = await Authored("approvedTwice", "TC-19", 19, "APPROVED", 3);
        await ReviewAsync(rows, acme, project, twice, 1, "APPROVED", ct);
        await ReviewAsync(rows, acme, project, twice, 3, "APPROVED", ct);

        // condition drift: no case_condition rows, because the comparison is the snapshot against the library
        var stable = ids.NewId();
        var edited = ids.NewId();
        var retitled = ids.NewId();
        var deletedEntry = ids.NewId();
        var editedPost = ids.NewId();
        await ConditionAsync(rows, stable, acme, project, "Log in as standard user", "PRE", StandardUser, false, ct);
        await ConditionAsync(rows, edited, acme, project, "Log in as standard user", "PRE", AdminUser, false, ct);
        await ConditionAsync(rows, retitled, acme, project, "Seed billing data (v2)", "PRE", StandardUser, false, ct);
        await ConditionAsync(rows, deletedEntry, acme, project, "Log in as standard user", "PRE", StandardUser, true, ct);
        await ConditionAsync(rows, editedPost, acme, project, "Tear down the tenant", "POST", AdminUser, false, ct);

        var conditionEdited = await Authored("conditionEdited", "TC-20", 20, "DRAFT", 1);
        await VersionAsync(rows, acme, conditionEdited, 1, Snapshot(Entry(edited, "Log in as standard user", StandardUser), string.Empty), ct);
        var conditionUnchanged = await Authored("conditionUnchanged", "TC-21", 21, "DRAFT", 1);
        await VersionAsync(rows, acme, conditionUnchanged, 1, Snapshot(Entry(stable, "Log in as standard user", StandardUser), string.Empty), ct);
        var conditionRetitled = await Authored("conditionRetitled", "TC-22", 22, "DRAFT", 1);
        await VersionAsync(rows, acme, conditionRetitled, 1, Snapshot(Entry(retitled, "Seed billing data", StandardUser), string.Empty), ct);
        var conditionDeleted = await Authored("conditionDeleted", "TC-23", 23, "DRAFT", 1);
        await VersionAsync(rows, acme, conditionDeleted, 1, Snapshot(Entry(deletedEntry, "Log in as standard user", StandardUser), string.Empty), ct);
        var postEdited = await Authored("postconditionEdited", "TC-24", 24, "DRAFT", 1);
        await VersionAsync(
            rows, acme, postEdited, 1,
            Snapshot(Entry(stable, "Log in as standard user", StandardUser), Entry(editedPost, "Tear down the tenant", StandardUser)), ct);
        var noConditions = await Authored("caseWithoutConditions", "TC-25", 25, "DRAFT", 1);
        await VersionAsync(rows, acme, noConditions, 1, Snapshot(string.Empty, string.Empty), ct);
        await Authored("caseWithoutAVersion", "TC-26", 26, "DRAFT", 1);
        var oldDrift = await Authored("driftInAnOldVersion", "TC-27", 27, "DRAFT", 2);
        await VersionAsync(rows, acme, oldDrift, 1, Snapshot(Entry(edited, "Log in as standard user", StandardUser), string.Empty), ct);
        await VersionAsync(rows, acme, oldDrift, 2, Snapshot(Entry(edited, "Log in as standard user", AdminUser), string.Empty), ct);

        var manualRun = ids.NewId();
        var oldRun = ids.NewId();
        var ciRun = ids.NewId();
        var oldCiRun = ids.NewId();
        await RunAsync(rows, manualRun, acme, project, "TR-1", 1, "MANUAL", ct);
        await RunAsync(rows, oldRun, acme, project, "TR-2", 2, "MANUAL", ct);
        await RunAsync(rows, ciRun, acme, project, "TR-3", 3, "INGESTED", ct);
        await RunAsync(rows, oldCiRun, acme, project, "TR-4", 4, "INGESTED", ct);

        await ExecutionAsync(rows, acme, project, manualRun, planned, null, null, null, ct);
        await ExecutionAsync(rows, acme, project, manualRun, recent, now - WellInside, null, null, ct);
        await ExecutionAsync(rows, acme, project, manualRun, ancient, now - WellOutside, null, null, ct);
        await ExecutionAsync(rows, acme, project, manualRun, revisited, now - WellInside, "FAILED", null, ct);
        await ExecutionAsync(rows, acme, project, oldRun, revisited, now - WellOutside, "PASSED", "1.0.0", ct);
        await ExecutionAsync(rows, acme, project, manualRun, inARelease, now - WellInside, "BLOCKED", "4.2.0", ct);
        await ExecutionAsync(rows, acme, project, oldCiRun, ciStopped, now - WellOutside, null, null, ct);
        await ExecutionAsync(rows, acme, project, ciRun, ciReporting, now - WellInside, null, null, ct);
        await ExecutionAsync(rows, acme, project, oldCiRun, ciByHand, now - WellOutside, null, null, ct);
        await ExecutionAsync(rows, acme, project, manualRun, ciByHand, now - WellInside, null, null, ct);
        await ExecutionAsync(rows, acme, project, oldRun, ciNever, now - WellOutside, null, null, ct);
        await ExecutionAsync(rows, acme, project, ciRun, undeclared, now - WellInside, null, null, ct);
        await ExecutionAsync(rows, acme, project, oldCiRun, lapsed, now - WellOutside, null, null, ct);
        await ExecutionAsync(rows, acme, project, ciRun, impossible, now - WellInside, null, null, ct);

        // documentation links
        var space = ids.NewId();
        var specPage = ids.NewId();
        var movedPage = ids.NewId();
        var deletedPage = ids.NewId();
        var deletedBlock = ids.NewId();
        var otherSpace = ids.NewId();
        var otherPage = ids.NewId();
        var otherBlock = ids.NewId();
        await SpaceAsync(rows, space, acme, project, "Acme docs", ct);
        await PageAsync(rows, specPage, acme, space, project, "DOC-1", 1, "Checkout spec", false, ct);
        await PageVersionAsync(rows, specPage, 1, now - WellOutside, ct);
        await BlockAsync(rows, docs.SpecBlock, acme, specPage, 0, "A refund may be issued within 180 days.", ct);
        await BlockAsync(rows, docs.LongBlock, acme, specPage, 1, LongStatement, ct);
        await BlockAsync(rows, docs.EmptyBlock, acme, specPage, 2, string.Empty, ct);
        await PageAsync(rows, movedPage, acme, space, project, "DOC-2", 2, "Payments spec", false, ct);
        await PageVersionAsync(rows, movedPage, 1, now - WellOutside, ct);
        await PageVersionAsync(rows, movedPage, 2, now - TimeSpan.FromDays(5), ct);
        await BlockAsync(rows, docs.MovedBlock, acme, movedPage, 0, "Captures expire after 7 days.", ct);
        await PageAsync(rows, deletedPage, acme, space, project, "DOC-3", 3, "Withdrawn spec", true, ct);
        await PageVersionAsync(rows, deletedPage, 1, now - WellOutside, ct);
        await BlockAsync(rows, deletedBlock, acme, deletedPage, 0, "Superseded statement.", ct);
        await SpaceAsync(rows, otherSpace, acme, otherProject, "Other docs", ct);
        await PageAsync(rows, otherPage, acme, otherSpace, otherProject, "DOC-4", 4, "Another product's spec", false, ct);
        await PageVersionAsync(rows, otherPage, 1, now - WellOutside, ct);
        await BlockAsync(rows, otherBlock, acme, otherPage, 0, "Not this product.", ct);

        var linked = await Authored("linked", "TC-29", 29, "DRAFT", 1);
        await DatedVersionAsync(rows, linked, now - WellInside, ct);
        await LinkAsync(rows, docs.LinkedLink, acme, linked, docs.SpecBlock, "VERIFIES", ct);
        var linkedMoved = await Authored("linkedToAMovedSpec", "TC-30", 30, "DRAFT", 1);
        await DatedVersionAsync(rows, linkedMoved, now - WellInside, ct);
        await LinkAsync(rows, ids.NewId(), acme, linkedMoved, docs.MovedBlock, "VERIFIES", ct);
        var linkedTwice = await Authored("linkedTwice", "TC-31", 31, "DRAFT", 1);
        await DatedVersionAsync(rows, linkedTwice, now - WellInside, ct);
        await LinkAsync(rows, ids.NewId(), acme, linkedTwice, docs.LongBlock, "DERIVED_FROM", ct);
        await LinkAsync(rows, ids.NewId(), acme, linkedTwice, docs.EmptyBlock, "REFERENCES", ct);
        var linkedDeletedPage = await Authored("linkedToADeletedPage", "TC-32", 32, "DRAFT", 1);
        await DatedVersionAsync(rows, linkedDeletedPage, now - WellInside, ct);
        await LinkAsync(rows, ids.NewId(), acme, linkedDeletedPage, deletedBlock, "VERIFIES", ct);
        var linkedAcross = await Authored("linkedAcrossProjects", "TC-33", 33, "DRAFT", 1);
        await DatedVersionAsync(rows, linkedAcross, now - WellInside, ct);
        await LinkAsync(rows, ids.NewId(), acme, linkedAcross, otherBlock, "VERIFIES", ct);
        var linkedRemoved = await Plain("linkedAndRemoved", "TC-34", 34, true, "MANUAL");
        await LinkAsync(rows, ids.NewId(), acme, linkedRemoved, docs.SpecBlock, "VERIFIES", ct);
        var linkedNoVersion = await Authored("linkedWithoutAVersion", "TC-35", 35, "DRAFT", 1);
        await LinkAsync(rows, ids.NewId(), acme, linkedNoVersion, docs.SpecBlock, "VERIFIES", ct);
        var linkedOutside = await Authored("linkedOutside", "TC-36", 36, "DRAFT", 1);
        await DatedVersionAsync(rows, linkedOutside, now - WellInside, ct);
        await LinkAsync(rows, ids.NewId(), acme, linkedOutside, docs.SpecBlock, "VERIFIES", ct);
        await GitLinkAsync(rows, docs.GitLink, acme, "TEST_CASE", linkedOutside, ct);
        await UrlLinkAsync(rows, docs.UrlLink, acme, "TEST_CASE", linkedOutside, ct);
        await Authored("externallyLinkedSuite", "TC-37", 37, "DRAFT", 1);
        await GitLinkAsync(rows, ids.NewId(), acme, "SUITE", suite, ct);
        var linkedOutsideRemoved = await Plain("linkedOutsideAndRemoved", "TC-38", 38, true, "MANUAL");
        await UrlLinkAsync(rows, ids.NewId(), acme, "TEST_CASE", linkedOutsideRemoved, ct);

        var oneOfTwo = await Authored("linkedToOneMovedSpecOfTwo", "TC-39", 39, "DRAFT", 1);
        await DatedVersionAsync(rows, oneOfTwo, now - WellInside, ct);
        await LinkAsync(rows, ids.NewId(), acme, oneOfTwo, docs.SpecBlock, "VERIFIES", ct);
        await LinkAsync(rows, ids.NewId(), acme, oneOfTwo, docs.MovedBlock, "DERIVED_FROM", ct);
        var onlyOutside = await Authored("linkedOnlyOutside", "TC-40", 40, "DRAFT", 1);
        await DatedVersionAsync(rows, onlyOutside, now - WellInside, ct);
        await UrlLinkAsync(rows, ids.NewId(), acme, "TEST_CASE", onlyOutside, ct);
        var byReference = await Authored("linkedByReferenceOnly", "TC-41", 41, "DRAFT", 1);
        await DatedVersionAsync(rows, byReference, now - WellInside, ct);
        await LinkAsync(rows, ids.NewId(), acme, byReference, docs.SpecBlock, "REFERENCES", ct);

        // the owner check
        await PersonAsync(rows, people["colleague"], acme, "colleague", "Cass Ollie", "ACTIVE", ct);
        await PersonAsync(rows, people["deactivated"], acme, "gone", "Dee Activated", "DEACTIVATED", ct);
        await PersonAsync(rows, people["invitee"], acme, "invitee", "Ivy Newcomer", "INVITED", ct);
        await PersonAsync(rows, people["stranger"], acme, "stranger", "Stan Ranger", "ACTIVE", ct);
        await PersonAsync(rows, people["contractor"], acme, "contractor", "Con Tractor", "ACTIVE", ct);
        await MembershipAsync(rows, acme, people["colleague"], "ACTIVE", ct);
        await MembershipAsync(rows, acme, people["deactivated"], "ACTIVE", ct);
        await MembershipAsync(rows, acme, people["invitee"], "INVITED", ct);
        await MembershipAsync(rows, acme, people["contractor"], "REMOVED", ct);
        await Owned("ownedByAColleague", "TC-42", 42, people["colleague"]);
        await Owned("ownedByADeactivatedAccount", "TC-43", 43, people["deactivated"]);
        await Owned("ownedByAnOffboardedColleague", "TC-44", 44, people["contractor"]);
        await Owned("ownedByAStranger", "TC-45", 45, people["stranger"]);
        await Owned("ownedByAnInvitee", "TC-46", 46, people["invitee"]);
        await Owned("unowned", "TC-47", 47, null);

        // the completeness check
        var dimension = ids.NewId();
        var checkout = ids.NewId();
        await DimensionAsync(rows, dimension, acme, project, ct);
        await ClassificationValueAsync(rows, checkout, acme, dimension, ct);

        async Task Classified(Guid caseId) => await ClassifyAsync(rows, acme, caseId, checkout, dimension, ct);

        var complete = await Authored("complete", "TC-48", 48, "APPROVED", 1);
        await StepAsync(rows, acme, complete, 0, "Pay", "A receipt", ct);
        await Classified(complete);
        var withoutSteps = await Authored("approvedWithoutSteps", "TC-49", 49, "APPROVED", 1);
        await ExpectedOutcomeAsync(rows, withoutSteps, "The order is placed", ct);
        await Classified(withoutSteps);
        var withoutExpected = await Authored("approvedWithoutAnExpectedResult", "TC-50", 50, "APPROVED", 1);
        await StepAsync(rows, acme, withoutExpected, 0, "Pay", null, ct);
        await Classified(withoutExpected);
        var caseLevel = await Authored("approvedWithACaseLevelOutcome", "TC-51", 51, "APPROVED", 1);
        await StepAsync(rows, acme, caseLevel, 0, "Pay", null, ct);
        await ExpectedOutcomeAsync(rows, caseLevel, "The order is placed", ct);
        await Classified(caseLevel);
        var blank = await Authored("approvedWithABlankExpectedResult", "TC-52", 52, "APPROVED", 1);
        await StepAsync(rows, acme, blank, 0, "Pay", "   ", ct);
        await ExpectedOutcomeAsync(rows, blank, "  ", ct);
        await Classified(blank);
        var unclassified = await Authored("approvedWithoutAClassification", "TC-53", 53, "APPROVED", 1);
        await StepAsync(rows, acme, unclassified, 0, "Pay", "A receipt", ct);
        await Authored("draftMissingEverything", "TC-54", 54, "DRAFT", 1);
        await Authored("deprecatedMissingEverything", "TC-55", 55, "DEPRECATED", 1);
        var unmigrated = await Authored("anUnmigratedScenario", "TC-56", 56, "APPROVED", 1);
        await ScenarioAsync(rows, unmigrated, "Given a basket\nWhen I pay\nThen I get a receipt", ct);
        await Classified(unmigrated);
        var emptyScenario = await Authored("anApprovedEmptyScenario", "TC-57", 57, "APPROVED", 1);
        await ScenarioAsync(rows, emptyScenario, "   ", ct);
        await Classified(emptyScenario);
        var gherkin = await Authored("anApprovedGherkinCase", "TC-58", 58, "APPROVED", 1);
        await LensAsync(rows, gherkin, ct);
        await GherkinStepAsync(rows, acme, gherkin, 0, "GIVEN", "a basket", ct);
        await GherkinStepAsync(rows, acme, gherkin, 1, "WHEN", "I pay", ct);
        await GherkinStepAsync(rows, acme, gherkin, 2, "THEN", "I get a receipt", ct);
        await Classified(gherkin);
        var assertsNothing = await Authored("aGherkinCaseThatAssertsNothing", "TC-59", 59, "APPROVED", 1);
        await LensAsync(rows, assertsNothing, ct);
        await GherkinStepAsync(rows, acme, assertsNothing, 0, "GIVEN", "a basket", ct);
        await GherkinStepAsync(rows, acme, assertsNothing, 1, "WHEN", "I pay", ct);
        await Classified(assertsNothing);

        async Task Owned(string marker, string key, long seq, Guid? owner)
        {
            var id = cases[marker] = ids.NewId();
            await OwnedCaseAsync(rows, id, acme, project, suite, key, seq, owner, ct);
        }
    }

    private async Task WriteUmbraAsync(
        CompanyTransaction rows,
        Guid umbra,
        Guid project,
        Guid suite,
        Dictionary<string, Guid> cases,
        Guid contractor,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await ProjectDefaultsAsync(rows, umbra, project, ct);
        await SuiteAsync(rows, suite, umbra, project, ct);
        cases["foreign"] = ids.NewId();
        await CaseAsync(rows, cases["foreign"], umbra, project, suite, "TC-1", 1, false, "MANUAL", ct);

        cases["foreignLinked"] = ids.NewId();
        await CaseAsync(rows, cases["foreignLinked"], umbra, project, suite, "TC-2", 2, false, "MANUAL", ct);
        var space = ids.NewId();
        var page = ids.NewId();
        var block = ids.NewId();
        await SpaceAsync(rows, space, umbra, project, "Umbra docs", ct);
        await PageAsync(rows, page, umbra, space, project, "DOC-1", 1, "Umbra spec", false, ct);
        await PageVersionAsync(rows, page, 1, now - WellOutside, ct);
        await BlockAsync(rows, block, umbra, page, 0, "Umbra's statement.", ct);
        await LinkAsync(rows, ids.NewId(), umbra, cases["foreignLinked"], block, "VERIFIES", ct);

        await MembershipAsync(rows, umbra, contractor, "ACTIVE", ct);
        cases["foreignOwned"] = ids.NewId();
        await OwnedCaseAsync(rows, cases["foreignOwned"], umbra, project, suite, "TC-3", 3, contractor, ct);
    }

    private static Task ProjectDefaultsAsync(CompanyTransaction rows, Guid company, Guid project, CancellationToken ct) =>
        rows.ExecuteAsync("SELECT tcms_seed_project_defaults(@company, @project)", ct, ("company", company), ("project", project));

    private static Task SuiteAsync(CompanyTransaction rows, Guid id, Guid company, Guid project, CancellationToken ct) =>
        rows.ExecuteAsync(
            """
            INSERT INTO suite (id, company_id, project_id, key, key_seq, name, position, lifecycle_status, deleted_at)
            VALUES (@id, @company, @project, 'TS-1', 1, 'Root', 0, 'APPROVED', NULL)
            """,
            ct,
            ("id", id),
            ("company", company),
            ("project", project));

    /// <summary>A case whose automation columns are the subject, and its v1 at the database's now.</summary>
    private static async Task CaseAsync(
        CompanyTransaction rows, Guid id, Guid company, Guid project, Guid suite, string key, long seq, bool deleted, string automation, CancellationToken ct)
    {
        await rows.ExecuteAsync(
            """
            INSERT INTO test_case
                (id, company_id, project_id, suite_id, key, key_seq, title, step_format, priority, lifecycle_status, automation_status,
                 not_automatable_reason, created_at, updated_at, deleted_at)
            VALUES (@id, @company, @project, @suite, @key, @seq, @title, 'STRUCTURED', 'MEDIUM', 'DRAFT', @automation,
                    CASE WHEN @automation = 'NOT_AUTOMATABLE' THEN 'Requires visual judgement' END, now(), now(),
                    CASE WHEN @deleted THEN TIMESTAMPTZ '2026-01-01T00:00:00Z' END)
            """,
            ct,
            ("id", id),
            ("company", company),
            ("project", project),
            ("suite", suite),
            ("key", key),
            ("seq", seq),
            ("title", $"Case {key}"),
            ("automation", automation),
            ("deleted", deleted));
        await rows.ExecuteAsync(
            """
            INSERT INTO test_case_version (id, company_id, case_id, version_no, snapshot, content_hash, created_at)
            VALUES (gen_random_uuid(), @company, @case, 1, CAST('{}' AS jsonb), @hash, now())
            """,
            ct,
            ("company", company),
            ("case", id),
            ("hash", $"hash-{key}"));
    }

    /// <summary>A case whose lifecycle status and the version it stands on are the subject; no version row is written.</summary>
    private static Task AuthoredCaseAsync(
        CompanyTransaction rows, Guid id, Guid company, Guid project, Guid suite, string key, long seq, string lifecycle, int version, CancellationToken ct) =>
        rows.ExecuteAsync(
            """
            INSERT INTO test_case
                (id, company_id, project_id, suite_id, key, key_seq, title, step_format, priority, lifecycle_status, automation_status,
                 current_version_no, created_at, updated_at, deleted_at)
            VALUES (@id, @company, @project, @suite, @key, @seq, @title, 'STRUCTURED', 'MEDIUM', @lifecycle, 'MANUAL', @version, now(), now(), NULL)
            """,
            ct,
            ("id", id),
            ("company", company),
            ("project", project),
            ("suite", suite),
            ("key", key),
            ("seq", seq),
            ("title", $"Case {key}"),
            ("lifecycle", lifecycle),
            ("version", version));

    private static Task OwnedCaseAsync(
        CompanyTransaction rows, Guid id, Guid company, Guid project, Guid suite, string key, long seq, Guid? owner, CancellationToken ct) =>
        rows.ExecuteAsync(
            """
            INSERT INTO test_case
                (id, company_id, project_id, suite_id, key, key_seq, title, step_format, priority, lifecycle_status, automation_status,
                 owner_id, created_at, updated_at, deleted_at)
            VALUES (@id, @company, @project, @suite, @key, @seq, @title, 'STRUCTURED', 'MEDIUM', 'DRAFT', 'MANUAL', CAST(@owner AS uuid), now(), now(), NULL)
            """,
            ct,
            ("id", id),
            ("company", company),
            ("project", project),
            ("suite", suite),
            ("key", key),
            ("seq", seq),
            ("title", $"Case {key}"),
            ("owner", owner));

    private static Task ReviewAsync(
        CompanyTransaction rows, Guid company, Guid project, Guid caseId, int versionNo, string state, CancellationToken ct) =>
        rows.ExecuteAsync(
            """
            INSERT INTO review
                (id, company_id, project_id, subject_type, subject_id, subject_version_no, state, required_peer_reviews, approved_by,
                 approved_at, created_at, created_by)
            VALUES (gen_random_uuid(), @company, @project, 'CASE', @case, @version, @state, 0, NULL,
                    CASE WHEN @state = 'APPROVED' THEN now() END, now(), NULL)
            """,
            ct,
            ("company", company),
            ("project", project),
            ("case", caseId),
            ("version", versionNo),
            ("state", state));

    private static Task ConditionAsync(
        CompanyTransaction rows, Guid id, Guid company, Guid project, string title, string type, string[] body, bool deleted, CancellationToken ct) =>
        rows.ExecuteAsync(
            """
            INSERT INTO condition (id, company_id, project_id, title, type, body, created_at, updated_at, deleted_at)
            VALUES (@id, @company, @project, @title, @type, CAST(@body AS jsonb), now(), now(),
                    CASE WHEN @deleted THEN TIMESTAMPTZ '2026-01-01T00:00:00Z' END)
            """,
            ct,
            ("id", id),
            ("company", company),
            ("project", project),
            ("title", title),
            ("type", type),
            ("body", JsonSerializer.Serialize(body)),
            ("deleted", deleted));

    private static Task VersionAsync(CompanyTransaction rows, Guid company, Guid caseId, int versionNo, string snapshot, CancellationToken ct) =>
        rows.ExecuteAsync(
            """
            INSERT INTO test_case_version (id, company_id, case_id, version_no, snapshot, content_hash, created_at)
            VALUES (gen_random_uuid(), @company, @case, @version, CAST(@snapshot AS jsonb), @hash, now())
            """,
            ct,
            ("company", company),
            ("case", caseId),
            ("version", versionNo),
            ("snapshot", snapshot),
            ("hash", $"hash-{caseId:N}-v{versionNo}"));

    /// <summary>A snapshot carrying these resolved condition entries and nothing else the statement reads, named as the view's members serialize.</summary>
    private static string Snapshot(string preconditions, string postconditions) =>
        $"{{\"title\":\"as the API served it\",\"preconditions\":[{preconditions}],\"postconditions\":[{postconditions}]}}";

    private static string Entry(Guid conditionId, string title, string[] body) =>
        $"{{\"id\":\"{Guid.Empty}\",\"position\":0,\"conditionId\":\"{conditionId}\",\"title\":\"{title}\",\"body\":{JsonSerializer.Serialize(body)},"
        + "\"inline\":false,\"inherited\":false,\"inheritedFrom\":null}";

    private static Task RunAsync(
        CompanyTransaction rows, Guid id, Guid company, Guid project, string key, long seq, string source, CancellationToken ct) =>
        rows.ExecuteAsync(
            """
            INSERT INTO test_run (id, company_id, project_id, key, key_seq, name, status, source, configuration_id, created_at, updated_at)
            VALUES (@id, @company, @project, @key, @seq, 'Recompute fixture run', 'IN_PROGRESS', @source,
                    (SELECT c.id FROM configuration c WHERE c.project_id = @project LIMIT 1), now(), now())
            """,
            ct,
            ("id", id),
            ("company", company),
            ("project", project),
            ("key", key),
            ("seq", seq),
            ("source", source));

    /// <summary>One execution; a null <paramref name="executedAt"/> is a planned row with no result, and the status kind is ignored for it.</summary>
    private static async Task ExecutionAsync(
        CompanyTransaction rows,
        Guid company,
        Guid project,
        Guid run,
        Guid caseId,
        DateTimeOffset? executedAt,
        string? statusKind,
        string? releaseVersion,
        CancellationToken ct)
    {
        await rows.ExecuteAsync(
            """
            INSERT INTO test_execution
                (id, company_id, project_id, run_id, case_id, case_version_id, status_id, executed_at, release_version, created_at, updated_at)
            VALUES (gen_random_uuid(), @company, @project, @run, @case,
                    (SELECT v.id FROM test_case_version v WHERE v.case_id = @case AND v.version_no = 1),
                    CASE WHEN CAST(@at AS timestamptz) IS NULL THEN NULL
                         ELSE (SELECT s.id FROM case_status s
                                WHERE s.project_id = @project AND (CAST(@kind AS text) IS NULL OR s.kind = CAST(@kind AS text))
                                LIMIT 1) END,
                    CAST(@at AS timestamptz), CAST(@release AS text), now(), now())
            """,
            ct,
            ("company", company),
            ("project", project),
            ("run", run),
            ("case", caseId),
            ("at", executedAt?.UtcDateTime),
            ("kind", statusKind),
            ("release", releaseVersion));
        if (executedAt is not null && statusKind is not null)
        {
            var recorded = await rows.QueryAsync(
                "SELECT s.kind FROM test_execution e JOIN case_status s ON s.id = e.status_id WHERE e.case_id = @case AND e.run_id = @run",
                reader => reader.GetString(0),
                ct,
                ("case", caseId),
                ("run", run));
            if (recorded.Count != 1 || recorded[0] != statusKind)
            {
                throw new InvalidOperationException($"Fixture: project {project} has no case_status of kind {statusKind}.");
            }
        }
    }

    private static Task SpaceAsync(CompanyTransaction rows, Guid id, Guid company, Guid project, string name, CancellationToken ct) =>
        rows.ExecuteAsync(
            "INSERT INTO doc_space (id, company_id, project_id, name) VALUES (@id, @company, @project, @name)",
            ct,
            ("id", id),
            ("company", company),
            ("project", project),
            ("name", name));

    private static Task PageAsync(
        CompanyTransaction rows, Guid id, Guid company, Guid space, Guid project, string key, long seq, string title, bool deleted, CancellationToken ct) =>
        rows.ExecuteAsync(
            """
            INSERT INTO doc_page
                (id, company_id, space_id, project_id, key, key_seq, path, slug, title, status, current_version_no, created_at, updated_at, deleted_at)
            VALUES (@id, @company, @space, @project, @key, @seq, CAST(@path AS ltree), @slug, @title, 'PUBLISHED', 1, now(), now(),
                    CASE WHEN @deleted THEN TIMESTAMPTZ '2026-01-01T00:00:00Z' END)
            """,
            ct,
            ("id", id),
            ("company", company),
            ("space", space),
            ("project", project),
            ("key", key),
            ("seq", seq),
            ("path", $"p{seq}"),
            ("slug", $"page-{seq}"),
            ("title", title),
            ("deleted", deleted));

    /// <summary>One authored version of a page at a stated moment: the left-hand side of the staleness comparison.</summary>
    private static Task PageVersionAsync(CompanyTransaction rows, Guid pageId, int versionNo, DateTimeOffset createdAt, CancellationToken ct) =>
        rows.ExecuteAsync(
            """
            INSERT INTO doc_page_version (id, company_id, page_id, version_no, snapshot, content_hash, created_at)
            SELECT gen_random_uuid(), p.company_id, p.id, @version, CAST('{}' AS jsonb), @hash, @at FROM doc_page p WHERE p.id = @page
            """,
            ct,
            ("page", pageId),
            ("version", versionNo),
            ("hash", $"hash-{pageId:N}-{versionNo}"),
            ("at", createdAt.UtcDateTime));

    private static Task BlockAsync(
        CompanyTransaction rows, Guid id, Guid company, Guid page, int position, string text, CancellationToken ct) =>
        rows.ExecuteAsync(
            """
            INSERT INTO doc_block (id, company_id, page_id, position, block_type, content)
            VALUES (@id, @company, @page, @position, 'paragraph', jsonb_build_object('text', CAST(@text AS text)))
            """,
            ct,
            ("id", id),
            ("company", company),
            ("page", page),
            ("position", position),
            ("text", text));

    private static Task LinkAsync(
        CompanyTransaction rows, Guid id, Guid company, Guid caseId, Guid block, string relationship, CancellationToken ct) =>
        rows.ExecuteAsync(
            """
            INSERT INTO doc_link (id, company_id, source_type, source_id, target_kind, target_block_id, relationship)
            VALUES (@id, @company, 'TEST_CASE', @case, 'DOC_BLOCK', @block, @relationship)
            """,
            ct,
            ("id", id),
            ("company", company),
            ("case", caseId),
            ("block", block),
            ("relationship", relationship));

    private static Task GitLinkAsync(CompanyTransaction rows, Guid id, Guid company, string sourceType, Guid sourceId, CancellationToken ct) =>
        rows.ExecuteAsync(
            """
            INSERT INTO doc_link
                (id, company_id, source_type, source_id, target_kind, external_repo, external_path, external_line_start, external_line_end,
                 external_commit_sha, relationship)
            VALUES (@id, @company, @type, @source, 'EXTERNAL_GIT', 'acme/checkout', 'src/Refund.java', 40, 58, '4f9c2b1', 'VERIFIES')
            """,
            ct,
            ("id", id),
            ("company", company),
            ("type", sourceType),
            ("source", sourceId));

    private static Task UrlLinkAsync(CompanyTransaction rows, Guid id, Guid company, string sourceType, Guid sourceId, CancellationToken ct) =>
        rows.ExecuteAsync(
            """
            INSERT INTO doc_link (id, company_id, source_type, source_id, target_kind, external_url, relationship)
            VALUES (@id, @company, @type, @source, 'EXTERNAL_URL', 'https://specs.acme.test/refunds', 'REFERENCES')
            """,
            ct,
            ("id", id),
            ("company", company),
            ("type", sourceType),
            ("source", sourceId));

    /// <summary>A case's v1 at a stated moment, so the staleness comparison has a stated left and right.</summary>
    private static Task DatedVersionAsync(CompanyTransaction rows, Guid caseId, DateTimeOffset createdAt, CancellationToken ct) =>
        rows.ExecuteAsync(
            """
            INSERT INTO test_case_version (id, company_id, case_id, version_no, snapshot, content_hash, created_at)
            SELECT gen_random_uuid(), c.company_id, c.id, 1, CAST('{}' AS jsonb), @hash, @at FROM test_case c WHERE c.id = @case
            """,
            ct,
            ("case", caseId),
            ("hash", $"hash-{caseId:N}"),
            ("at", createdAt.UtcDateTime));

    private static Task PersonAsync(
        CompanyTransaction rows, Guid id, Guid company, string label, string name, string status, CancellationToken ct) =>
        rows.ExecuteAsync(
            """
            INSERT INTO app_user (id, email, canonical_name, status, locale, timezone, created_at, updated_at)
            VALUES (@id, CAST(@email AS citext), @name, @status, 'en', 'UTC', now(), now())
            """,
            ct,
            ("id", id),
            ("email", $"cehealth-{label}@{company:N}.test"),
            ("name", name),
            ("status", status));

    private static Task MembershipAsync(CompanyTransaction rows, Guid company, Guid user, string status, CancellationToken ct) =>
        rows.ExecuteAsync(
            """
            INSERT INTO company_membership (company_id, user_id, display_name, status, invited_at)
            VALUES (@company, @user, @name, @status, now())
            """,
            ct,
            ("company", company),
            ("user", user),
            ("name", $"Member {user.ToString()[..8]}"),
            ("status", status));

    private static Task DimensionAsync(CompanyTransaction rows, Guid id, Guid company, Guid project, CancellationToken ct) =>
        rows.ExecuteAsync(
            """
            INSERT INTO classification_dimension (id, company_id, project_id, key, name, cardinality, controlled, hierarchical, locked, position)
            VALUES (@id, @company, @project, 'cehealth-feature', 'Feature', 'MULTI', true, false, false, 0)
            """,
            ct,
            ("id", id),
            ("company", company),
            ("project", project));

    private static Task ClassificationValueAsync(CompanyTransaction rows, Guid id, Guid company, Guid dimension, CancellationToken ct) =>
        rows.ExecuteAsync(
            """
            INSERT INTO classification_value (id, company_id, dimension_id, parent_id, path, name, position, deleted_at)
            VALUES (@id, @company, @dimension, NULL, CAST('checkout' AS ltree), 'Checkout', 0, NULL)
            """,
            ct,
            ("id", id),
            ("company", company),
            ("dimension", dimension));

    private static Task ClassifyAsync(CompanyTransaction rows, Guid company, Guid caseId, Guid value, Guid dimension, CancellationToken ct) =>
        rows.ExecuteAsync(
            "INSERT INTO case_classification (company_id, case_id, value_id, dimension_id) VALUES (@company, @case, @value, @dimension)",
            ct,
            ("company", company),
            ("case", caseId),
            ("value", value),
            ("dimension", dimension));

    private Task StepAsync(CompanyTransaction rows, Guid company, Guid caseId, int position, string action, string? expected, CancellationToken ct) =>
        rows.ExecuteAsync(
            """
            INSERT INTO test_step (id, company_id, case_id, position, action, expected_result)
            VALUES (@id, @company, @case, @position, @action, CAST(@expected AS text))
            """,
            ct,
            ("id", ids.NewId()),
            ("company", company),
            ("case", caseId),
            ("position", position),
            ("action", action),
            ("expected", expected));

    private Task GherkinStepAsync(
        CompanyTransaction rows, Guid company, Guid caseId, int position, string keyword, string action, CancellationToken ct) =>
        rows.ExecuteAsync(
            """
            INSERT INTO test_step (id, company_id, case_id, position, keyword, action)
            VALUES (@id, @company, @case, @position, @keyword, @action)
            """,
            ct,
            ("id", ids.NewId()),
            ("company", company),
            ("case", caseId),
            ("position", position),
            ("keyword", keyword),
            ("action", action));

    private static Task ExpectedOutcomeAsync(CompanyTransaction rows, Guid caseId, string outcome, CancellationToken ct) =>
        rows.ExecuteAsync("UPDATE test_case SET expected_outcome = @outcome WHERE id = @case", ct, ("outcome", outcome), ("case", caseId));

    private static Task LensAsync(CompanyTransaction rows, Guid caseId, CancellationToken ct) =>
        rows.ExecuteAsync("UPDATE test_case SET step_format = 'GHERKIN' WHERE id = @case", ct, ("case", caseId));

    private static Task ScenarioAsync(CompanyTransaction rows, Guid caseId, string source, CancellationToken ct) =>
        rows.ExecuteAsync(
            "UPDATE test_case SET step_format = 'GHERKIN', gherkin_source = @source WHERE id = @case", ct, ("source", source), ("case", caseId));

    private sealed record DocIds(Guid SpecBlock, Guid LongBlock, Guid EmptyBlock, Guid MovedBlock, Guid LinkedLink, Guid GitLink, Guid UrlLink);
}
