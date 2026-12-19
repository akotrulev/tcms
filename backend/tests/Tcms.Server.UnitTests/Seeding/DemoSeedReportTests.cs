using Tcms.Server.Seeding;

namespace Tcms.Server.UnitTests.Seeding;

/// <summary>Java's <c>DemoSeedReportTest</c>.</summary>
[TestFixture]
public sealed class DemoSeedReportTests
{
    [Test]
    public void Should_AppearAndMarkTheRunIncomplete_When_SomethingIsRefused()
    {
        var report = new DemoSeedReport();
        report.Refusal(DemoElement.Artifact, "Artifact 'Sandbox test cards' was refused: Invalid {description=[too long]}");

        Assert.Multiple(() =>
        {
            Assert.That(report.IsComplete, Is.False);
            Assert.That(report.Render(), Does.Contain("Refusals"));
            Assert.That(report.Render(), Does.Contain("Artifact 'Sandbox test cards' was refused"));
        });
    }

    [Test]
    public void Should_BeCompleteAndSayNothingOfRefusals_When_ThereAreNone()
    {
        var report = new DemoSeedReport();
        report.Line("Northwind  (northwind)", "project WEB — Storefront Web");

        Assert.Multiple(() =>
        {
            Assert.That(report.IsComplete, Is.True);
            Assert.That(report.Render(), Does.Not.Contain("Refusals"));
        });
    }

    [Test]
    public void Should_StayComplete_When_OnlyANoteIsMade()
    {
        var report = new DemoSeedReport();
        report.Note("MOB already holds cases and was left alone. --force adds more.");

        Assert.Multiple(() =>
        {
            Assert.That(report.IsComplete, Is.True);
            Assert.That(report.Render(), Does.Contain("Notes"));
        });
    }

    [Test]
    public void Should_GroupLinesByCompanyAndAlignTheCredentials_When_Rendered()
    {
        var report = new DemoSeedReport();
        report.Line("A  (a)", "first");
        report.Line("B  (b)", "second");
        report.Line("A  (a)", "third");
        report.Credential("lead@a.test", "Test Lead", "A");

        Assert.That(report.Render(), Is.EqualTo(
            "\nSeeded demo data\n================\n\nA  (a)\n  first\n  third\n\nB  (b)\n  second\n"
            + "\nSign in with any of these — the password is the same for all of them.\n\n"
            + "  EMAIL                        ROLE               COMPANY\n"
            + "  lead@a.test                  Test Lead          A\n"
            + "\n  password: tcms-demo-2026\n"));
    }
}
