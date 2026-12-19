using System.Text;
using Tcms.Http;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Stages and runs the company export the way the Java <c>ExportCompanyTest</c> did (plan 026 Q7): companies come
/// into existence through <c>provision-company</c> with a first project, evidence is an <c>attachment</c> row plus,
/// optionally, its bytes under the runner's evidence root at the row's key (<c>companyId/ownerId/uuid</c>, the shape
/// <c>BlobUpload.key</c> builds), and an export is read back whole.
/// </summary>
public sealed class ExportFlow(OperatorVerbFlow verbs, OperatorVerbRunner runner, Seed seed, IIdGenerator ids)
{
    /// <summary>The bytes every staged evidence file holds.</summary>
    public static readonly byte[] EvidenceBytes = Encoding.UTF8.GetBytes("the screenshot behind a failed verdict\n");

    /// <summary>A company provisioned with a first project whose key is as distinctive as its slug.</summary>
    public async Task<ProvisionedCompany> ProvisionedAsync(string prefix, CancellationToken cancellationToken)
    {
        var key = $"X{ids.NewId().ToString("N")[^9..].ToUpperInvariant()}";
        var draft = CompanyDraft.For(prefix, ids).WithFirstProject(key, $"{prefix} Product");
        var output = await verbs.ProvisionedAsync(draft, cancellationToken);
        return new ProvisionedCompany(
            output.CompanyId,
            draft.Slug,
            key,
            output.ProjectId ?? throw new AssertionException($"no first project was reported:{Environment.NewLine}{output.Run}"),
            output.AdminUserId);
    }

    /// <summary>An attachment row in <paramref name="companyId"/>; its bytes are on disk only when <paramref name="writeBytes"/>.</summary>
    public async Task<StagedEvidence> EvidenceAsync(Guid companyId, bool writeBytes, CancellationToken cancellationToken)
    {
        var attachmentId = ids.NewId();
        var storageKey = $"{companyId}/{ids.NewId()}/{ids.NewId()}";
        if (writeBytes)
        {
            var path = Path.Combine(runner.EvidenceRoot, storageKey);
            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? runner.EvidenceRoot);
            await File.WriteAllBytesAsync(path, EvidenceBytes, cancellationToken);
        }

        await seed.AttachmentAsync(companyId, attachmentId, ids.NewId(), storageKey, EvidenceBytes.Length, cancellationToken);
        return new StagedEvidence(attachmentId, storageKey);
    }

    /// <summary>Exports <paramref name="slug"/>, asserting exit 0 with the run as evidence, and reads the archive.</summary>
    public async Task<ExportArchive> ExportedAsync(string slug, CancellationToken cancellationToken)
    {
        var path = verbs.ArchivePath($"{slug}-{ids.NewId():N}.zip");
        var run = await verbs.ExportAsync(slug, path, cancellationToken);
        Assert.That(run.ExitCode, Is.EqualTo(0), $"exporting '{slug}':{Environment.NewLine}{run}");
        return await ExportArchive.ReadAsync(path, cancellationToken);
    }
}

/// <summary>What <see cref="ExportFlow.ProvisionedAsync"/> provisioned.</summary>
public sealed record ProvisionedCompany(Guid CompanyId, string Slug, string ProjectKey, Guid ProjectId, Guid AdminUserId);

/// <summary>A staged attachment row and the key its bytes live (or would live) at.</summary>
public sealed record StagedEvidence(Guid AttachmentId, string StorageKey);
