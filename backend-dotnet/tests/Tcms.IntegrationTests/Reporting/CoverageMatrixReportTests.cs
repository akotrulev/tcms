using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Reporting;

/// <summary>
/// The coverage matrix: a specification's statements with the latest result of the cases that verify each. Ported from
/// <c>backend/src/test/java/com/tcms/reporting/CoverageMatrixReportTest.java</c>.
/// </summary>
public static class CoverageMatrixReportTests
{
    private const string Summary = "Coverage";
    private const string Refunds = "Refunds";
    private const string Payouts = "· Payouts";
    private const string Disputes = "· Disputes";
    private const string Preamble = "(before the first heading)";

    [Category("DotnetOnly")]
    public abstract class MatrixFixture : DotnetOnlyTest
    {
        protected CoverageMatrixWorld World { get; private set; } = null!;

        protected ReportComputationFlow Reports => new(App, World.Acme, Cancellation);

        protected ReportComputationFlow UmbraReports => new(App, World.Umbra, Cancellation);

        protected string SpecParameters => $$"""{"docPageId":"{{World.Spec}}"}""";

        [SetUp]
        public async Task SeedTheSpecification()
        {
            World = await new CoverageMatrixSeeder(Seed).SeedAsync(Cancellation);
            var refresh = new ReportingRefreshFlow(App);
            await refresh.FactsAsync(World.Acme.Company, Cancellation);
            await refresh.FactsAsync(World.Umbra.Company, Cancellation);
        }
    }

    public sealed class Statements : MatrixFixture
    {
        [Test]
        public async Task Should_CountListItemsAndTheLinkedParagraph_When_CountingStatements()
        {
            var model = await Reports.CoverageAsync(SpecParameters);

            Assert.That(model.Value("Statements"), Is.EqualTo("6"));
        }

        [Test]
        public async Task Should_GiveALinkedParagraphARowInItsOwnSection_When_ACaseVerifiesIt()
        {
            var model = await Reports.CoverageAsync(SpecParameters);

            Assert.Multiple(() =>
            {
                Assert.That(
                    model.RowsOf(Payouts).Select(row => row[0]), Has.None.Contains("three working days"), Payouts);
                Assert.That(
                    model.RowsOf(Refunds).Where(row => row[0].Contains("three working days")).Select(row => row[1]),
                    Has.Some.Contains("TC-3"),
                    Refunds);
            });
        }

        [Test]
        public async Task Should_SayThereIsNothingToCover_When_ThePageIsProseOnly()
        {
            var model = await Reports.CoverageAsync($$"""{"docPageId":"{{World.ProsePage}}"}""");

            Assert.Multiple(() =>
            {
                Assert.That(model.Value("Statements"), Is.EqualTo("0"));
                Assert.That(model.Value("Coverage"), Is.EqualTo("—"));
                Assert.That(model.NarrativeOf(Summary), Does.Contain("nothing to cover"));
                Assert.That(model.TableOf(Summary), Is.Null);
            });
        }
    }

    public sealed class Coverage : MatrixFixture
    {
        [Test]
        public async Task Should_ReadAsNotCovered_When_NoLinkVerifiesTheStatement()
        {
            var model = await Reports.CoverageAsync(SpecParameters);

            Assert.That(
                model.RowsOf(Refunds).Where(row => row[0].Contains("expired card")).Select(row => new[] { row[1], row[2] }),
                Has.Some.EqualTo(new[] { "—", "Not covered" }));
        }

        [Test]
        public async Task Should_RankTheStatementFailing_When_OneOfItsCasesFails()
        {
            var model = await Reports.CoverageAsync(SpecParameters);

            string[][] expected =
            [
                ["Verified", "3", "50.0%"],
                ["Failing", "1", "16.7%"],
                ["Not run", "1", "16.7%"],
                ["Not covered", "1", "16.7%"],
            ];
            Assert.That(model.RowsOf(Summary), Is.EqualTo(expected));
        }

        [Test]
        public async Task Should_ReadAsNotRun_When_TheOnlyCaseWasNeverExecuted()
        {
            var model = await Reports.CoverageAsync(SpecParameters);

            Assert.That(
                model.RowsOf(Refunds)
                    .Where(row => row[0].Contains("three working days"))
                    .Select(row => new[] { row[2], row[3] }),
                Has.Some.EqualTo(new[] { "Not run", "—" }));
        }

        [Test]
        public async Task Should_ListTheStatementOnce_When_TheSameLinkIsRecordedTwice()
        {
            var model = await Reports.CoverageAsync(SpecParameters);

            Assert.That(
                model.RowsOf(Refunds).Where(row => row[0].Contains("original payment method")), Has.Exactly(1).Items);
        }
    }

    public sealed class Results : MatrixFixture
    {
        [Test]
        public async Task Should_ReadTheLatestResult_When_AFailedCaseLaterPassed()
        {
            var model = await Reports.CoverageAsync(SpecParameters);

            string[][] expected =
            [
                [
                    "Payouts run on the schedule the merchant chose.", "TC-4 — Payout schedule is honoured", "PASSED",
                    "2026-04-06 10:00",
                ],
            ];
            Assert.That(model.RowsOf(Payouts), Is.EqualTo(expected));
        }

        [Test]
        public async Task Should_NameThePolicy_When_Computed()
        {
            var model = await Reports.CoverageAsync(SpecParameters);

            Assert.That(model.Value("Aggregation policy"), Does.Contain("LATEST"));
        }

        [Test]
        public async Task Should_RecordTheDocumentItsVersionAndStatus_When_Computed()
        {
            var model = await Reports.CoverageAsync(SpecParameters);

            Assert.Multiple(() =>
            {
                Assert.That(model.Value("Document version"), Is.EqualTo("v4"));
                Assert.That(model.Value("Document status"), Is.EqualTo("PUBLISHED"));
                Assert.That(model.Value("Document"), Is.EqualTo("DOC-1 — Payments"));
            });
        }
    }

    public sealed class Spine : MatrixFixture
    {
        [Test]
        public async Task Should_FollowTheDocumentsOrder_When_LayingOutSections()
        {
            var model = await Reports.CoverageAsync(SpecParameters);

            Assert.That(
                model.Sections.Select(section => section.Heading),
                Is.EqualTo(new[] { Summary, Preamble, Refunds, Payouts, Disputes }));
        }

        [Test]
        public async Task Should_FileItUnderThePreamble_When_AStatementPrecedesEveryHeading()
        {
            var model = await Reports.CoverageAsync(SpecParameters);

            string[][] expected =
            [
                ["Every amount is in minor units.", "TC-1 — Full refund is credited", "PASSED", "2026-04-06 09:00"],
            ];
            Assert.That(model.RowsOf(Preamble), Is.EqualTo(expected));
        }

        [Test]
        public async Task Should_KeepTheHeadingAndSaySo_When_ItHasNoStatements()
        {
            var model = await Reports.CoverageAsync(SpecParameters);

            Assert.Multiple(() =>
            {
                Assert.That(model.TableOf(Disputes), Is.Null);
                Assert.That(model.NarrativeOf(Disputes), Does.Contain("No statements"));
            });
        }
    }

    public sealed class Absences : MatrixFixture
    {
        [Test]
        public async Task Should_ShowEveryStatementAsAGap_When_NothingIsLinked()
        {
            var model = await Reports.CoverageAsync($$"""{"docPageId":"{{World.UnlinkedPage}}"}""");

            Assert.Multiple(() =>
            {
                Assert.That(model.Value("Statements"), Is.EqualTo("1"));
                Assert.That(model.Value("Coverage"), Is.EqualTo("0.0%"));
                Assert.That(model.RowsOf(Summary), Has.Some.EqualTo(new[] { "Not covered", "1", "100.0%" }));
            });
        }

        [Test]
        public void Should_Refuse_When_ThePageIsUnknown()
        {
            var refusal = Assert.CatchAsync<ArgumentException>(
                () => Reports.CoverageAsync($$"""{"docPageId":"{{Ids.NewId()}}"}"""));

            Assert.That(refusal?.Message, Does.Contain("no documentation page"));
        }

        [Test]
        public async Task Should_Refuse_When_ThePageIsSoftDeleted()
        {
            await Seed.DocPageDeletedAsync(World.Acme.Company, World.Spec, Cancellation);

            Assert.CatchAsync<ArgumentException>(() => Reports.CoverageAsync(SpecParameters));
        }

        [Test]
        public async Task Should_RefuseTheSiblingCompanysPage_When_AskedFromAnotherCompany()
        {
            var parameters = $$"""{"docPageId":"{{World.UmbraPage}}"}""";

            Assert.CatchAsync<ArgumentException>(() => Reports.CoverageAsync(parameters));
            var own = await UmbraReports.CoverageAsync(parameters);

            Assert.That(own.Value("Statements"), Is.EqualTo("1"), "its own company's page");
        }

        [Test]
        public void Should_Refuse_When_NoPageIsNamed()
        {
            var refusal = Assert.CatchAsync<ArgumentException>(() => Reports.CoverageWithNoParametersAsync());

            Assert.That(refusal?.Message, Does.Contain("docPageId"));
        }
    }
}
