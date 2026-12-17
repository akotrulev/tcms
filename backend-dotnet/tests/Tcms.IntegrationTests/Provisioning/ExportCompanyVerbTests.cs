using System.Text;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Provisioning;

/// <summary>
/// <c>export-company</c> — a complete archive, and nothing of anybody else's, driven through the verb. Ported from the
/// Java <c>ExportCompanyTest</c> (<c>backend/src/test/java/com/tcms/provisioning/</c>): alpha is the company exported,
/// beta the paired company that must never appear in alpha's archive, gamma owns a row naming bytes that are not on
/// disk, and delta is a bare <c>company</c> row that was never provisioned. Each test stages only the companies it
/// needs, through <c>provision-company</c>, as the Java did.
/// </summary>
/// <remarks>
/// Not ported: the two context refusals (<c>theExportRefusesWithNoCompanyContext</c>,
/// <c>theExportRefusesWhenTheContextNamesAnotherCompany</c>). They call the service under a context the test opened;
/// the verb opens its own from the slug, so no verb run reaches either guard. They are B9's service-level unit tests
/// (plan 026 D21). The manifest is read as JSON, not matched as Jackson's pretty-printed text.
/// </remarks>
[TestFixture]
[Category("DotnetOnly")]
public sealed class ExportCompanyVerbTests : OperatorVerbTest
{
    private const string PasswordDigest = "$2a$10$7cexportfixturedigestnotarealbcrypthashvalue0";
    private const string SecretHint = "xoxb-…9f2";

    private static readonly string[] SentinelTables =
        ["case_status", "classification_dimension", "company_membership", "key_sequence", "role_assignment"];

    [Test]
    public async Task Should_MatchACountPastEveryPolicyForEveryWalkedTable_When_ACompanyIsExported()
    {
        var alpha = await Exports.ProvisionedAsync("exp-alpha", Cancellation);
        await Exports.ProvisionedAsync("exp-beta", Cancellation);
        await Exports.EvidenceAsync(alpha.CompanyId, writeBytes: true, Cancellation);
        await Seed.NotificationChannelAsync(alpha.CompanyId, alpha.ProjectId, Encoding.UTF8.GetBytes("7c-webhook-ciphertext"), SecretHint, Cancellation);

        var archive = await Exports.ExportedAsync(alpha.Slug, Cancellation);

        var scoped = await Coverage.CompanyScopedTablesAsync(archive.Manifest, Cancellation);
        var underRead = await Coverage.UnderReadTablesAsync(archive, alpha.CompanyId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(scoped, Is.Not.Empty, "precondition: tables were walked, or this asserts nothing");
            Assert.That(underRead, Is.Empty,
                "tables the export under-read: forty of them at zero is a lost company context, one is that table's statement");
        });
    }

    [Test]
    public async Task Should_CarryNothingOfTheOtherCompany_When_ACompanyIsExported()
    {
        var alpha = await Exports.ProvisionedAsync("exp-alpha", Cancellation);
        var beta = await Exports.ProvisionedAsync("exp-beta", Cancellation);
        await Exports.EvidenceAsync(alpha.CompanyId, writeBytes: true, Cancellation);
        var betaEvidence = await Exports.EvidenceAsync(beta.CompanyId, writeBytes: true, Cancellation);

        var archive = await Exports.ExportedAsync(alpha.Slug, Cancellation);

        var leaks = archive.EntriesCarrying([beta.CompanyId.ToString(), beta.Slug, beta.ProjectKey, betaEvidence.StorageKey]);
        Assert.That(leaks, Is.Empty, "archive entries carrying another company's data, over the bytes of every entry");
    }

    [Test]
    public async Task Should_CarryNoCredentialValue_When_TheCompanyHoldsCredentials()
    {
        var alpha = await Exports.ProvisionedAsync("exp-alpha", Cancellation);
        await Seed.MemberPasswordDigestAsync(alpha.CompanyId, PasswordDigest, Cancellation);
        var tokenId = await Seed.ApiTokenAsync(alpha.CompanyId, alpha.AdminUserId, RoleIds.AutomationService, SecretMint.ApiToken(), null, Cancellation);
        var channelId = await Seed.NotificationChannelAsync(
            alpha.CompanyId, alpha.ProjectId, Encoding.UTF8.GetBytes("7c-webhook-ciphertext"), SecretHint, Cancellation);
        var credentials = await Rows.CredentialsOfAsync(alpha.CompanyId, tokenId, channelId, Cancellation);
        Assert.That(credentials, Has.All.Not.Null.And.All.Not.Empty, "precondition: the four credentials exist, or this asserts nothing");

        var archive = await Exports.ExportedAsync(alpha.Slug, Cancellation);

        Assert.That(archive.EntriesCarrying(credentials.OfType<string>()), Is.Empty,
            "archive entries carrying a credential or its digest: searched by value, so a renamed key cannot hide one");
    }

    [Test]
    public async Task Should_KeepTheSecretHintAndDropTheSecret_When_AChannelIsExported()
    {
        var alpha = await Exports.ProvisionedAsync("exp-alpha", Cancellation);
        await Seed.NotificationChannelAsync(alpha.CompanyId, alpha.ProjectId, Encoding.UTF8.GetBytes("7c-webhook-ciphertext"), SecretHint, Cancellation);

        var archive = await Exports.ExportedAsync(alpha.Slug, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(archive.ColumnsOf("notification_channel"), Does.Contain("secret_hint"));
            Assert.That(archive.ColumnsOf("notification_channel"), Does.Not.Contain("secret"));
            Assert.That(archive.ValuesOf("notification_channel", "secret_hint"), Is.EqualTo(new[] { SecretHint }),
                "the only part of the credential that was ever designed to leave the table");
        });
    }

    [Test]
    public async Task Should_DescribeItselfInTheManifestWrittenLast_When_ACompanyIsExported()
    {
        var alpha = await Exports.ProvisionedAsync("exp-alpha", Cancellation);

        var archive = await Exports.ExportedAsync(alpha.Slug, Cancellation);

        var manifest = archive.Manifest;
        Assert.Multiple(() =>
        {
            Assert.That(archive.EntryNames[^1], Is.EqualTo(ExportArchive.ManifestEntry),
                "written last, so a killed process cannot leave a manifest-bearing archive");
            Assert.That(manifest.FormatVersion, Is.EqualTo(1));
            Assert.That(manifest.Complete, Is.True);
            Assert.That(manifest.Company.Slug, Is.EqualTo(alpha.Slug));
            Assert.That(manifest.Company.Id, Is.EqualTo(alpha.CompanyId.ToString()));
            Assert.That(ExportCoverage.RedactedFrom(manifest, "membership_invitation"), Does.Contain("token_hash"));
            Assert.That(ExportCoverage.RedactedFrom(manifest, "app_user"), Does.Contain("password_hash"));
            Assert.That(manifest.ExcludedTables.Select(table => table.Reason), Does.Contain("CREDENTIAL_ONLY"));
            Assert.That(manifest.LogoBlob, Is.EqualTo("no writer in this build"));
            Assert.That(manifest.SchemaVersion, Is.Not.Empty, "the schema head is the one fact a future importer checks first");
            Assert.That(manifest.Sentinels.Keys, Is.SupersetOf(SentinelTables),
                "recorded, not only checked: a months-old archive shows the vocabularies were there");
        });
    }

    [Test]
    public async Task Should_RefuseAndLeaveNoFile_When_TheCompanyWasNeverProvisioned()
    {
        var delta = CompanyDraft.For("exp-delta", Ids).Slug;
        await Seed.BareCompanyAsync(delta, Cancellation);
        var path = Verbs.ArchivePath($"{delta}.zip");

        var run = await Verbs.ExportAsync(delta, path, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(1),
                $"a half-provisioned company and a lost context both read zero from every policed table:{Environment.NewLine}{run}");
            Assert.That(run.Output, Does.Contain("sentinel table"));
            Assert.That(File.Exists(path), Is.False, "exit 1 means no file was written at all");
            Assert.That(File.Exists($"{path}.partial"), Is.False);
        });
    }

    [Test]
    public async Task Should_NameEverySentinelTable_When_TheRefusalIsForAnUnprovisionedCompany()
    {
        var delta = CompanyDraft.For("exp-delta", Ids).Slug;
        await Seed.BareCompanyAsync(delta, Cancellation);

        var run = await Verbs.ExportAsync(delta, Verbs.ArchivePath($"{delta}.zip"), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(1), run.ToString());
            Assert.That(SentinelTables.Where(table => !run.Output.Contains(table, StringComparison.Ordinal)), Is.Empty,
                "a refusal that only ever names the first sentinel leaves the other four decorative");
        });
    }

    [Test]
    public async Task Should_RefuseAndLeaveNoFile_When_NoCompanyHasTheSlug()
    {
        var slug = CompanyDraft.For("exp-nobody", Ids).Slug;
        var path = Verbs.ArchivePath($"{slug}.zip");

        var run = await Verbs.ExportAsync(slug, path, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(1), run.ToString());
            Assert.That(run.Stdout, Does.Contain($"No company on this instance has the slug '{slug}'."));
            Assert.That(File.Exists(path), Is.False);
        });
    }

    [Test]
    public async Task Should_ArchiveTheEvidenceBytesUnchanged_When_TheBytesAreOnDisk()
    {
        var alpha = await Exports.ProvisionedAsync("exp-alpha", Cancellation);
        var evidence = await Exports.EvidenceAsync(alpha.CompanyId, writeBytes: true, Cancellation);

        var archive = await Exports.ExportedAsync(alpha.Slug, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(archive.Bytes(ExportArchive.EvidenceEntry(evidence.StorageKey)), Is.EqualTo(ExportFlow.EvidenceBytes),
                "equality, not existence: only equality catches a stream copied from the wrong key");
            Assert.That(archive.Manifest.Blobs.Keys, Does.Contain("evidence"));
            Assert.That(archive.Manifest.MissingBlobs, Is.Empty);
        });
    }

    [Test]
    public async Task Should_WriteTheArchiveAndExitThree_When_ARowNamesBytesThatAreGone()
    {
        var gamma = await Exports.ProvisionedAsync("exp-gamma", Cancellation);
        var missing = await Exports.EvidenceAsync(gamma.CompanyId, writeBytes: false, Cancellation);
        var path = Verbs.ArchivePath($"{gamma.Slug}.zip");

        var run = await Verbs.ExportAsync(gamma.Slug, path, Cancellation);

        Assert.That(run.ExitCode, Is.EqualTo(3),
            $"exit 3, not 0: an offboarding script must tell a complete copy from the best available one:{Environment.NewLine}{run}");
        var archive = await ExportArchive.ReadAsync(path, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(run.Stdout, Does.Contain("INCOMPLETE — 1 row(s) name bytes that are not on disk."));
            Assert.That(run.Stdout, Does.Contain($"  attachment {missing.AttachmentId}"));
            Assert.That(archive.Manifest.Complete, Is.False);
            Assert.That(archive.Manifest.MissingBlobs.Select(blob => (blob.Table, blob.Id, blob.StorageKey)),
                Is.EqualTo(new[] { ("attachment", missing.AttachmentId.ToString(), missing.StorageKey) }));
        });
    }

    [Test]
    public async Task Should_LeaveTheOtherCompanysBytesOut_When_ACompanyIsExported()
    {
        var alpha = await Exports.ProvisionedAsync("exp-alpha", Cancellation);
        var beta = await Exports.ProvisionedAsync("exp-beta", Cancellation);
        var alphaEvidence = await Exports.EvidenceAsync(alpha.CompanyId, writeBytes: true, Cancellation);
        await Exports.EvidenceAsync(beta.CompanyId, writeBytes: true, Cancellation);

        var archive = await Exports.ExportedAsync(alpha.Slug, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(archive.EntryNames.Where(entry => entry.Contains(beta.CompanyId.ToString(), StringComparison.Ordinal)), Is.Empty,
                "by entry name: the rows are the authority, not a sweep of the company's directory");
            Assert.That(archive.EntryNames, Does.Contain(ExportArchive.EvidenceEntry(alphaEvidence.StorageKey)));
        });
    }

    [Test]
    public async Task Should_AgreeEntryForEntry_When_AnUnchangedCompanyIsExportedTwice()
    {
        var alpha = await Exports.ProvisionedAsync("exp-alpha", Cancellation);
        await Exports.EvidenceAsync(alpha.CompanyId, writeBytes: true, Cancellation);

        var first = await Exports.ExportedAsync(alpha.Slug, Cancellation);
        var second = await Exports.ExportedAsync(alpha.Slug, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(second.EntryNames, Is.EqualTo(first.EntryNames), "diffability is how somebody proves an export complete");
            Assert.That(second.EntriesDifferingFrom(first), Is.Empty);
            Assert.That(second.Manifest.Tables.Select(table => table.Sha256), Is.EqualTo(first.Manifest.Tables.Select(table => table.Sha256)),
                "the manifest differs only in exportedAt");
        });
    }

    [Test]
    public async Task Should_PrintUsage_When_TheOutputPathIsMissing()
    {
        var run = await Verbs.ExportWithAsync([$"--slug={CompanyDraft.For("exp-usage", Ids).Slug}"], Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(2), run.ToString());
            Assert.That(run.Stdout, Does.Contain("Missing required argument --out"), run.ToString());
            Assert.That(run.Stdout, Does.Contain("Usage:"));
        });
    }
}
