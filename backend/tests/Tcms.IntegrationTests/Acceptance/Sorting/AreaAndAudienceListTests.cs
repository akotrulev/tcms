using System.Globalization;
using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Acceptance.Sorting;

/// <summary>
/// The Area and Audience lists: AC13, AC14 (API half) and AC15's case half of
/// <c>docs/specs/2026-12-20-issue-sorting-design.md</c>, with the cases of <c>docs/test-cases/040-issue-sorting.md</c>.
/// </summary>
[TestFixture]
public sealed class AreaAndAudienceListTests : HandTest
{
    [Test, Category("AC13"), Category("TP-040"), Category("TC-SORT-031")]
    public async Task Should_AddAndRenameBothLists_When_AManagerEditsThem()
    {
        var lists = Api.Classification(World.MaraSession);
        var created = await FileAsync(NewTask().With("areaId", World.Checkout).With("audienceId", World.Internal));

        await lists.CreateValueAsync(
            World.Alpha, new ClassificationValueInput(null, World.AreaDimension, "Search", null), HttpStatusCode.Created, Cancellation);
        await lists.CreateValueAsync(
            World.Alpha, new ClassificationValueInput(null, World.AudienceDimension, "Partners", null), HttpStatusCode.Created, Cancellation);
        await lists.UpdateValueAsync(
            World.Alpha, World.Checkout, new ClassificationValueInput(null, World.AreaDimension, "Cart page", null), HttpStatusCode.OK, Cancellation);
        var issue = await ReadAsync(created.Key);
        var area = await lists.DimensionAsync(World.Alpha, "area", Cancellation);
        var audience = await lists.DimensionAsync(World.Alpha, "audience", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(issue.Area?.Name, Is.EqualTo("Cart page"));
            Assert.That(area.Values.Select(value => value.Name), Is.EquivalentTo(new[] { "Payments", "Cart page", "Search" }));
            Assert.That(
                audience.Values.Select(value => value.Name),
                Is.EquivalentTo(new[] { "Customer facing", "Operator facing", "Internal", "Partners" }));
        });
    }

    [TestCase("add", TestName = "Should_RefuseAMember_When_TheyAddAValue")]
    [TestCase("rename", TestName = "Should_RefuseAMember_When_TheyRenameAValue")]
    [TestCase("retire", TestName = "Should_RefuseAMember_When_TheyRetireAValue")]
    [Category("AC13"), Category("TP-040"), Category("TC-SORT-051")]
    public async Task Should_RefuseAMember(string action)
    {
        var lists = Api.Classification(World.MilaSession);
        var input = new ClassificationValueInput(null, World.AudienceDimension, "Partners", null);
        var requests = new Dictionary<string, Func<Task<RestSharp.RestResponse>>>
        {
            ["add"] = () => lists.CreateValueRawAsync(World.Alpha, input, Cancellation),
            ["rename"] = () => lists.UpdateValueRawAsync(World.Alpha, World.Internal, input, Cancellation),
            ["retire"] = () => lists.RetireValueRawAsync(World.Alpha, World.Internal, Cancellation),
        };

        var response = await requests[action]();
        var audience = await lists.DimensionAsync(World.Alpha, "audience", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
            Assert.That(
                audience.Values.Select(value => value.Name),
                Is.EquivalentTo(new[] { "Customer facing", "Operator facing", "Internal" }));
        });
    }

    [Test, Category("AC13"), Category("TP-041"), Category("TC-SORT-032")]
    public async Task Should_StartWithThreeAudiencesAndNoAreas_When_AProjectIsCreated()
    {
        var project = await Api.Projects(World.AdaSession).CreateAsync(
            new ProjectInput(null, null, null, World.Mara, "FRSH", "Fresh"), HttpStatusCode.Created, Cancellation);
        var lists = Api.Classification(World.MaraSession);

        var area = await lists.DimensionAsync(project.Id, "area", Cancellation);
        var audience = await lists.DimensionAsync(project.Id, "audience", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(area.Values, Is.Empty);
            Assert.That(
                audience.Values.Select(value => value.Name),
                Is.EqualTo(new[] { "Customer facing", "Operator facing", "Internal" }));
        });
    }

    [Test, Category("AC13"), Category("TP-042"), Category("TC-SORT-031")]
    public async Task Should_ShowNoValueAndNoMark_When_TheIssuesAreaAndAudienceAreRetired()
    {
        var created = await FileAsync(NewTask().With("areaId", World.Checkout).With("audienceId", World.Internal), World.MilaAssistant);
        var lists = Api.Classification(World.MaraSession);

        var area = await lists.RetireValueRawAsync(World.Alpha, World.Checkout, Cancellation);
        var audience = await lists.RetireValueRawAsync(World.Alpha, World.Internal, Cancellation);
        var issue = await ReadAsync(created.Key);

        Assert.Multiple(() =>
        {
            Assert.That(area.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), area.Content);
            Assert.That(audience.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), audience.Content);
            Assert.That(issue.Area, Is.Null);
            Assert.That(issue.Audience, Is.Null);
            Assert.That(issue.Suggested, Is.Empty);
        });
    }

    [Test, Category("AC13"), Category("TP-042"), Category("TC-SORT-031")]
    public async Task Should_NoLongerShowOnTheTestCase_When_AnAreaIsRetired()
    {
        var suite = await SuiteAsync();
        var cases = Api.Cases(World.MilaSession);
        var testCase = await cases.CreateJsonAsync(
            World.Alpha,
            CaseBody.NewCase("Refund a captured payment", suite).With("classificationValueIds", new[] { World.Checkout }),
            null,
            HttpStatusCode.Created,
            Cancellation);

        await Api.Classification(World.MaraSession).RetireValueRawAsync(World.Alpha, World.Checkout, Cancellation);
        var read = await cases.GetAsync(World.Alpha, testCase.Id, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(read.Features, Does.Not.Contain("Checkout"));
            Assert.That(read.ClassificationValueIds, Does.Not.Contain(World.Checkout));
        });
    }

    [TestCase("areaId", "retired", TestName = "Should_RefuseAreaId_When_TheValueIsRetired")]
    [TestCase("areaId", "other project", TestName = "Should_RefuseAreaId_When_TheValueIsAnotherProjects")]
    [TestCase("areaId", "other list", TestName = "Should_RefuseAreaId_When_TheValueIsAnAudience")]
    [TestCase("areaId", "unknown", TestName = "Should_RefuseAreaId_When_NoValueHasTheId")]
    [TestCase("audienceId", "other list", TestName = "Should_RefuseAudienceId_When_TheValueIsAnArea")]
    [TestCase("audienceId", "unknown", TestName = "Should_RefuseAudienceId_When_NoValueHasTheId")]
    [Category("AC13"), Category("TP-044"), Category("TC-SORT-074")]
    public async Task Should_RefuseTheId(string field, string kind)
    {
        var values = new Dictionary<(string, string), Guid>
        {
            [("areaId", "retired")] = World.RetiredArea,
            [("areaId", "other project")] = World.BetaArea,
            [("areaId", "other list")] = World.Internal,
            [("areaId", "unknown")] = Ids.NewId(),
            [("audienceId", "other list")] = World.Payments,
            [("audienceId", "unknown")] = Ids.NewId(),
        };
        var existing = await FileAsync();
        var issues = Api.Issues(World.MilaSession);

        var edit = await issues.UpdateRawAsync(existing.Key, new CaseBody().With(field, values[(field, kind)]), Cancellation);
        var create = await issues.CreateRawAsync(NewTask("Refused").With(field, values[(field, kind)]), null, Cancellation);
        var issue = await ReadAsync(existing.Key);

        Assert.Multiple(() =>
        {
            Assert.That(edit.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), edit.Content);
            Assert.That(create.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), create.Content);
            Assert.That(ApiClient.ErrorFields(edit), Is.EqualTo(new[] { field }));
            Assert.That(ApiClient.ErrorFields(create), Is.EqualTo(new[] { field }));
            Assert.That(issue.Area, Is.Null);
            Assert.That(issue.Audience, Is.Null);
        });
    }

    [Test, Category("AC13"), Category("TP-048"), Category("TC-SORT-066")]
    public async Task Should_GiveEveryExistingProjectTheAudiences_When_TheDatabaseIsMigrated()
    {
        await using var database = await DatabaseBeforeSortingAsync();
        await using var session = await SqlSession.SuperuserAsync(database, Cancellation);
        await session.ExecuteAsync(
            """
            INSERT INTO company (id, slug, display_name) VALUES (gen_random_uuid(), 'aud-a', 'aud-a');
            INSERT INTO project (id, company_id, key, name, color)
            SELECT gen_random_uuid(), id, key, key, 'project-1' FROM company, (VALUES ('ONE'), ('TWO')) AS p(key) WHERE slug = 'aud-a';
            """,
            Cancellation);

        database.MigrateToLatest(Cancellation);
        var audiences = await session.StringsAsync(
            """
            SELECT p.key || ': ' || string_agg(v.name, ', ' ORDER BY v.position)
              FROM project p
              JOIN classification_dimension d ON d.project_id = p.id AND d.key = 'audience'
              JOIN classification_value v ON v.dimension_id = d.id
             GROUP BY p.key
             ORDER BY p.key
            """,
            Cancellation);

        Assert.That(
            audiences,
            Is.EqualTo(new[]
            {
                "ONE: Customer facing, Operator facing, Internal",
                "TWO: Customer facing, Operator facing, Internal",
            }));
    }

    [Test, Category("AC14"), Category("TP-045"), Category("TC-SORT-035")]
    public async Task Should_SayWhatEachListClassifies_When_TheVocabularyIsRead()
    {
        var dimensions = await Api.Classification(World.MilaSession).DimensionsAsync(World.Alpha, Cancellation);

        var area = dimensions.Single(dimension => dimension.Key == "area");
        var audience = dimensions.Single(dimension => dimension.Key == "audience");
        var others = dimensions.Where(dimension => dimension.Key != "area" && dimension.Key != "audience").ToList();
        Assert.Multiple(() =>
        {
            Assert.That(area.Name, Is.EqualTo("Area"));
            Assert.That(area.AppliesTo, Is.EqualTo(ClassificationDimensionAppliesTo.BOTH));
            Assert.That(area.Hierarchical, Is.False);
            Assert.That(audience.AppliesTo, Is.EqualTo(ClassificationDimensionAppliesTo.ISSUE));
            Assert.That(others, Is.Not.Empty);
            Assert.That(others.Select(dimension => dimension.AppliesTo), Is.All.EqualTo(ClassificationDimensionAppliesTo.CASE));
        });
    }

    [Test, Category("AC15"), Category("TP-061"), Category("TC-SORT-034")]
    public async Task Should_KeepBothAreas_When_ATestCaseIsGivenTwo()
    {
        var suite = await SuiteAsync();

        var testCase = await Api.Cases(World.MilaSession).CreateJsonAsync(
            World.Alpha,
            CaseBody.NewCase("Refund at checkout", suite).With("classificationValueIds", new[] { World.Payments, World.Checkout }),
            null,
            HttpStatusCode.Created,
            Cancellation);

        Assert.That(testCase.ClassificationValueIds, Is.EquivalentTo(new[] { World.Payments, World.Checkout }));
    }

    [Test, Category("AC14"), Category("AC15"), Category("TP-046"), Category("TC-SORT-034")]
    public async Task Should_RefuseTheWriteAndKeepTheCase_When_ATestCaseNamesAnAudience()
    {
        var suite = await SuiteAsync();
        var cases = Api.Cases(World.MilaSession);
        var testCase = await cases.CreateJsonAsync(
            World.Alpha,
            CaseBody.NewCase("Refund at checkout", suite).With("classificationValueIds", new[] { World.Payments }),
            null,
            HttpStatusCode.Created,
            Cancellation);

        var response = await cases.UpdateJsonRawAsync(
            World.Alpha,
            testCase.Id,
            CaseBody.Delta("Refund at checkout").With("classificationValueIds", new[] { World.Payments, World.Internal }),
            null,
            Cancellation);
        var read = await cases.GetAsync(World.Alpha, testCase.Id, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.ErrorFields(response), Is.EqualTo(new[] { "classificationValueIds" }));
            Assert.That(read.ClassificationValueIds, Is.EqualTo(new[] { World.Payments }));
        });
    }

    [Test, Category("AC14"), Category("TP-047"), Category("TC-SORT-065")]
    public async Task Should_KeepValueIdsAndCaseAssignments_When_AFeatureTreeIsMigrated()
    {
        var payments = Ids.NewId();
        var refunds = Ids.NewId();
        await using var database = await DatabaseBeforeSortingAsync();
        await using var session = await SqlSession.SuperuserAsync(database, Cancellation);
        await session.ExecuteAsync(
            string.Create(
                CultureInfo.InvariantCulture,
                $"""
                INSERT INTO company (id, slug, display_name) VALUES (gen_random_uuid(), 'area-b', 'area-b');
                INSERT INTO project (id, company_id, key, name, color)
                SELECT gen_random_uuid(), id, 'ALPHA', 'ALPHA', 'project-1' FROM company WHERE slug = 'area-b';
                INSERT INTO classification_dimension (id, company_id, project_id, key, name, cardinality, hierarchical, position)
                SELECT gen_random_uuid(), company_id, id, 'feature', 'Feature', 'MULTI', true, 3 FROM project;
                INSERT INTO classification_value (id, company_id, dimension_id, path, name)
                SELECT '{payments}', company_id, id, 'payments', 'Payments' FROM classification_dimension WHERE key = 'feature';
                INSERT INTO classification_value (id, company_id, dimension_id, parent_id, path, name)
                SELECT '{refunds}', company_id, dimension_id, id, 'payments.refunds', 'Refunds' FROM classification_value WHERE id = '{payments}';
                INSERT INTO suite (id, company_id, project_id, key, key_seq, name)
                SELECT gen_random_uuid(), company_id, id, 'ALPHA-TS-1', 1, 'Root' FROM project;
                INSERT INTO test_case (id, company_id, project_id, suite_id, key, key_seq, title)
                SELECT gen_random_uuid(), company_id, project_id, id, 'ALPHA-TC-' || n, n, 'Case ' || n FROM suite, generate_series(1, 5) AS n;
                INSERT INTO case_classification (company_id, case_id, value_id, dimension_id)
                SELECT c.company_id, c.id, v.id, v.dimension_id
                  FROM test_case c
                  JOIN classification_value v ON v.id = CASE WHEN c.key_seq <= 3 THEN '{payments}'::uuid ELSE '{refunds}'::uuid END;
                """),
            Cancellation);

        database.MigrateToLatest(Cancellation);
        var assigned = await session.StringsAsync(
            """
            SELECT v.id::text || ' | ' || v.name || ' | child=' || (v.parent_id IS NOT NULL) || ' | cases=' || count(c.case_id)
              FROM classification_value v
              JOIN classification_dimension d ON d.id = v.dimension_id AND d.key = 'area'
              JOIN case_classification c ON c.value_id = v.id
             GROUP BY v.id, v.name, v.parent_id
             ORDER BY v.name
            """,
            Cancellation);

        Assert.That(
            assigned,
            Is.EqualTo(new[]
            {
                $"{payments:D} | Payments | child=false | cases=3",
                $"{refunds:D} | Payments › Refunds | child=false | cases=2",
            }));
    }

    [Test, Category("AC14"), Category("TP-049"), Category("TC-SORT-037")]
    public async Task Should_CountByAreaInTheCaseListAndTheDashboard_When_CasesAreClassified()
    {
        var suite = await SuiteAsync();
        var refunds = await Seed.FeatureValueAsync(
            World.Company, World.Alpha, null, "Payments › Refunds", "refunds", null, 3, false, Cancellation);
        await CasesInAreasAsync(suite, World.Payments, World.Payments, World.Payments, refunds, refunds);

        var cases = Api.Cases(World.MilaSession);
        var inPayments = await cases.ListAsync(
            World.Alpha, CaseQuery.Of(("areaId", World.Payments.ToString("D"))), HttpStatusCode.OK, Cancellation);
        var inRefunds = await cases.ListAsync(
            World.Alpha, CaseQuery.Of(("areaId", refunds.ToString("D"))), HttpStatusCode.OK, Cancellation);
        var dashboard = await Api.Dashboards(World.MaraSession).ReadAsync(World.Alpha, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(inPayments.Total, Is.EqualTo(3));
            Assert.That(inRefunds.Total, Is.EqualTo(2));
            Assert.That(DashboardPanels.BarTotal(dashboard.ByFeature, World.Payments), Is.EqualTo(3));
            Assert.That(DashboardPanels.BarTotal(dashboard.ByFeature, refunds), Is.EqualTo(2));
        });
    }

    [Test, Category("AC14"), Category("TP-049"), Category("TC-SORT-036")]
    public async Task Should_SayAreaAndNotFeature_When_TheAggregateReportIsNarrowedByArea()
    {
        var seeded = await new AggregateSelectionSeeder(Seed).SeedAsync(Cancellation);
        await new ReportingRefreshFlow(Suite.App).FactsAsync(seeded.Acme.Company, Cancellation);

        var report = await new ReportComputationFlow(Suite.App, seeded.Acme, Cancellation)
            .AggregateAsync($$"""{"policy":"ALL","areaIds":["{{seeded.Payments}}"]}""");

        Assert.Multiple(() =>
        {
            Assert.That(report.Sections.Select(section => section.Heading), Does.Contain("Failures by area"));
            Assert.That(report.Sections.Select(section => section.Heading), Does.Not.Contain("Failures by feature"));
            Assert.That(
                report.Sections.SingleOrDefault(section => section.Heading == "Failures by area")?.Table?.Columns,
                Has.Member("Area"));
            Assert.That(report.Metadata, Has.Member(new Tcms.Reporting.ReportModel.Entry("Areas", "1 selected")));
            Assert.That(report.Metadata.Select(entry => entry.Label), Does.Not.Contain("Features"));
        });
    }
}
