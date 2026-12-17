using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Provisioning;

/// <summary>
/// No credential leaves this instance. Ported from the Java <c>ExportRedactionSweepTest</c>
/// (<c>backend/src/test/java/com/tcms/provisioning/</c>): every column in <c>information_schema.columns</c> whose name
/// suggests a credential is redacted (the manifest's <c>redactedColumns</c>), in an excluded table, or kept on purpose
/// with a reason (<see cref="ExportCoverage.KeptOnPurpose"/>) — computed, so it fails for a column that does not exist
/// yet. The manifest comes from an archive the verb wrote.
/// </summary>
/// <remarks>
/// Not ported: <c>everyKeepCarriesAReason</c>. Its subject was the product's <c>DELIBERATELY_KEPT</c>, which never
/// reaches the manifest; the kept list now lives in the harness, whose type makes a reason part of every entry (plan
/// 026 D21).
/// </remarks>
[TestFixture]
[Category("DotnetOnly")]
public sealed class ExportRedactionSweepTests : OperatorVerbTest
{
    private ExportArchive? archive;

    private ExportManifestDto Manifest => (archive ?? throw new InvalidOperationException("SetUp exports a company.")).Manifest;

    [SetUp]
    public async Task ExportAProvisionedCompany()
    {
        var company = await Exports.ProvisionedAsync("exp-sweep", Cancellation);
        archive = await Exports.ExportedAsync(company.Slug, Cancellation);
    }

    [Test]
    public async Task Should_RedactExcludeOrDeliberatelyKeepEverySuspectColumn_When_ACompanyIsExported()
    {
        var columns = await Coverage.ColumnsAsync(Cancellation);
        var unaccounted = await Coverage.UnaccountedSuspectColumnsAsync(Manifest, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(columns, Is.Not.Empty, "precondition: the catalogue was read, or the sweep asserts nothing");
            Assert.That(unaccounted, Is.Empty,
                "columns whose name suggests credential material, which the archive carries to a client, a DPO or a ticket. "
                + "Three ways out, each a decision: redact the column, exclude the whole table with a reason, or keep it "
                + "with a written reason in ExportCoverage.KeptOnPurpose (the four content_hash columns are content addresses)");
        });
    }

    [Test]
    public async Task Should_NameOnlyExistingColumns_When_RedactionsAndKeepsAreListed()
    {
        var staleRedactions = await Coverage.RedactionsNamingNoColumnAsync(Manifest, Cancellation);
        var staleKeeps = await Coverage.KeptEntriesNamingNoColumnAsync(Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(staleRedactions, Is.Empty, "a renamed secret column would be exported in full while the list looked complete");
            Assert.That(staleKeeps, Is.Empty, "a stale exemption is how the next column of that name slips through");
        });
    }

    [Test]
    public void Should_DropTheKnownSecretsByName_When_ACompanyIsExported()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ExportCoverage.ExclusionReason(Manifest, "api_token_lookup"), Is.EqualTo("CREDENTIAL_ONLY"),
                "the API-token digest's table since V36: excluded, not column-redacted");
            Assert.That(ExportCoverage.RedactedFrom(Manifest, "api_token"), Is.Empty, "the policed row holds no credential since V36");
            Assert.That(ExportCoverage.RedactedFrom(Manifest, "app_user"), Does.Contain("password_hash"));
            Assert.That(ExportCoverage.RedactedFrom(Manifest, "membership_invitation"), Does.Contain("token_hash"));
            Assert.That(ExportCoverage.RedactedFrom(Manifest, "notification_channel"), Does.Contain("secret"));
            Assert.That(ExportCoverage.RedactedFrom(Manifest, "identity_provider"),
                Is.SupersetOf(new[] { "client_secret_encrypted", "bind_password_encrypted" }));
        });
    }

    [Test]
    public void Should_KeepTheContentAddressesAndTheSecretHint_When_ACompanyIsExported()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ExportCoverage.RedactedFrom(Manifest, "test_case_version"), Is.Empty,
                "a blanket %hash% rule would destroy the integrity check on every snapshot in the archive");
            Assert.That(ExportCoverage.RedactedFrom(Manifest, "notification_channel"), Does.Not.Contain("secret_hint"));
        });
    }
}
