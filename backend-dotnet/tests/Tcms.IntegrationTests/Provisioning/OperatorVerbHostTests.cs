using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Provisioning;

/// <summary>
/// The operator verbs run without the web host. Ported from the Java <c>CliContextStartsTest</c>
/// (<c>backend/src/test/java/com/tcms/provisioning/</c>): the same jar was the server and the CLI, and the moment the
/// security configuration arrived the CLI's non-web context could not start — provisioning died before it reached a
/// database, and 165 web-context tests said nothing. The .NET form of that defect is a verb that needs the web host's
/// own settings or starts it. <see cref="OperatorVerbRunner"/> passes neither <c>ConnectionStrings:App</c> nor a session
/// signing key, and fails a run that has not returned within <see cref="OperatorVerbRunner.Deadline"/>.
/// </summary>
[TestFixture]
[Category("DotnetOnly")]
public sealed class OperatorVerbHostTests : OperatorVerbTest
{
    [Test]
    public async Task Should_ProvisionACompanyWithAWayIn_When_RunWithoutTheWebHostSettings()
    {
        var run = await Verbs.ProvisionAsync(CompanyDraft.For("cli-nonweb", Ids), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(0), run.ToString());
            Assert.That(new VerbOutput(run).InvitationLink, Is.Not.Null, "the CLI's whole job: a company with a way into it");
        });
    }

    [Test]
    public async Task Should_ReturnItsOwnExitCodeWithoutListening_When_TheVerbRefuses()
    {
        var run = await Verbs.GrantInstanceAdminAsync($"nobody-{Ids.NewId():N}@cli-nonweb.test", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(1), run.ToString());
            Assert.That(run.Stdout, Does.Contain("Nothing was granted."));
            Assert.That(run.Output, Does.Not.Contain("Now listening on"), "a verb that starts a server never exits");
        });
    }
}
