using Tcms.Documentation.Artifacts;
using Tcms.Documentation.Persistence;

namespace Tcms.Documentation.UnitTests.Artifacts;

/// <summary>
/// The status endpoint's two rules without a database: what it reads as a status, and what a row allows. Ported from
/// <c>backend/src/test/java/com/tcms/documentation/ArtifactCirculationTest.java</c>.
/// </summary>
public static class ArtifactCirculationTests
{
    public sealed class Parsing
    {
        [TestCase("ACTIVE", ArtifactStatuses.Active)]
        [TestCase("ARCHIVED", ArtifactStatuses.Archived)]
        [TestCase("  archived ", ArtifactStatuses.Archived)]
        public void Should_ReadTheCirculationValue_When_ItIsSpelledAnyWay(string candidate, string expected) =>
            Assert.That(ArtifactRules.ParseCirculation(candidate), Is.EqualTo(expected));

        [TestCase("SUPERSEDED")]
        [TestCase("")]
        [TestCase(" ")]
        [TestCase("DRAFT")]
        [TestCase("PUBLISHED")]
        [TestCase("DELETED")]
        [TestCase("active,archived")]
        [TestCase(null)]
        public void Should_RefuseTheValue_When_NobodyChoosesIt(string? candidate) =>
            Assert.That(ArtifactRules.ParseCirculation(candidate), Is.Null);
    }

    public sealed class Moving
    {
        [TestCase(ArtifactStatuses.Active)]
        [TestCase(ArtifactStatuses.Archived)]
        public void Should_StampTheActor_When_TheRowCirculates(string target)
        {
            var artifact = ArtifactRows.Registered();

            artifact.Circulate(target, ArtifactRows.Replacement, ArtifactRows.Now);

            Assert.Multiple(() =>
            {
                Assert.That(artifact.Status, Is.EqualTo(target));
                Assert.That(artifact.UpdatedBy, Is.EqualTo(ArtifactRows.Replacement));
                Assert.That(artifact.UpdatedAt, Is.EqualTo(ArtifactRows.Now.UtcDateTime));
                Assert.That(artifact.SupersededById, Is.Null);
                Assert.That(artifact.LockVersion, Is.EqualTo(1));
            });
        }

        [Test]
        public void Should_LeaveTheRow_When_SupersededIsAskedFor()
        {
            var artifact = ArtifactRows.Registered();

            Assert.Multiple(() =>
            {
                Assert.That(
                    () => artifact.Circulate(ArtifactStatuses.Superseded, ArtifactRows.Actor, ArtifactRows.Now),
                    Throws.ArgumentException);
                Assert.That(artifact.Status, Is.EqualTo(ArtifactStatuses.Active));
            });
        }

        [Test]
        public void Should_WriteStatusAndPointerTogether_When_TheRowIsSuperseded()
        {
            var artifact = ArtifactRows.Registered();

            artifact.SupersededBy(ArtifactRows.Replacement, ArtifactRows.Actor, ArtifactRows.Now);

            Assert.Multiple(() =>
            {
                Assert.That(artifact.Status, Is.EqualTo(ArtifactStatuses.Superseded));
                Assert.That(artifact.SupersededById, Is.EqualTo(ArtifactRows.Replacement));
                Assert.That(artifact.UpdatedBy, Is.EqualTo(ArtifactRows.Actor));
            });
        }
    }
}
