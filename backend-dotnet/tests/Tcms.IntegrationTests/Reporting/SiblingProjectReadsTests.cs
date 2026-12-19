using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Reporting;

/// <summary>
/// Two projects in ONE company: the only arrangement in which a dropped <c>project_id</c> predicate is observable, since
/// row-level security passes both projects' rows to one session. Every absence is paired with its control. Ported from
/// <c>backend/src/test/java/com/tcms/reporting/SiblingProjectReadsTest.java</c>.
/// </summary>
public static class SiblingProjectReadsTests
{
    [Category("DotnetOnly")]
    public abstract class SiblingFixture : DotnetOnlyTest
    {
        protected SiblingReadWorld World { get; private set; } = null!;

        protected ReportingReadFlow Reads => new(App, World.Home.Company, Cancellation);

        protected ReportingProbe Rows => new(Postgres.OwnerConnectionString);

        [SetUp]
        public async Task SeedBothProjects() => World = await new SiblingReadSeeder(Seed).SeedAsync(Cancellation);
    }

    /// <summary>What makes the reads below able to fail; it reaches no code under test, so it passes before the port does.</summary>
    public sealed class Reachability : SiblingFixture
    {
        [Test]
        public async Task Should_SeeBothProjectsRows_When_OneCompanySessionReads()
        {
            var projects = await Rows.CaseProjectIdsAsync(World.Home.Company, World.HomeCase, World.SiblingCase, Cancellation);

            Assert.That(projects, Is.EquivalentTo(new[] { World.Home.Project, World.Sibling.Project }));
        }
    }

    public sealed class Labels : SiblingFixture
    {
        [Test]
        public async Task Should_LabelACaseOnlyInItsOwnProject_When_AskedForASiblingsCase()
        {
            var fromHome = await Reads.CaseLabelsAsync(World.Home.Project, World.SiblingCase);
            var fromSibling = await Reads.CaseLabelsAsync(World.Sibling.Project, World.SiblingCase);

            Assert.Multiple(() =>
            {
                Assert.That(fromHome, Is.Empty, "bounded to the home project");
                Assert.That(fromSibling.Keys, Is.EqualTo(new[] { World.SiblingCase }), "the control");
            });
        }

        [Test]
        public async Task Should_NumberAVersionOnlyInItsOwnProject_When_AskedForASiblingsVersion()
        {
            var version = await Rows.VersionIdAsync(World.Home.Company, World.SiblingCase, 1, Cancellation);

            var fromHome = await Reads.CaseVersionNumbersAsync(World.Home.Project, version);
            var fromSibling = await Reads.CaseVersionNumbersAsync(World.Sibling.Project, version);

            Assert.Multiple(() =>
            {
                Assert.That(fromHome, Is.Empty, "bounded to the home project");
                Assert.That(fromSibling.Keys, Is.EqualTo(new[] { version }), "the control");
            });
        }

        [Test]
        public async Task Should_ListAQuarantineOnlyInItsOwnProject_When_ASiblingQuarantinedACase()
        {
            var fromHome = await Reads.QuarantinedCasesAsync(World.Home.Project);
            var fromSibling = await Reads.QuarantinedCasesAsync(World.Sibling.Project);

            Assert.Multiple(() =>
            {
                Assert.That(fromHome, Is.Empty, "the home project has quarantined nothing");
                Assert.That(fromSibling, Has.Count.EqualTo(1), "the control");
            });
        }
    }

    public sealed class Pages : SiblingFixture
    {
        [Test]
        public async Task Should_FindAPageOnlyInItsOwnProject_When_AskedForASiblingsPage()
        {
            var fromHome = await Reads.FindPageAsync(World.Home.Project, World.SiblingPage);
            var fromSibling = await Reads.FindPageAsync(World.Sibling.Project, World.SiblingPage);

            Assert.Multiple(() =>
            {
                Assert.That(fromHome, Is.Null, "bounded to the home project");
                Assert.That(fromSibling, Is.Not.Null, "the control");
            });
        }
    }
}
