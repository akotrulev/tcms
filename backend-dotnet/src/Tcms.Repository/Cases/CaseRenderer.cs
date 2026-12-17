using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Repository.Persistence;
using Tcms.Storage;
using Tcms.Storage.Persistence;
using Tcms.Tenancy.Persistence;
using TestCaseRow = Tcms.Repository.Persistence.TestCase;
using CaseView = Tcms.Http.Contract.TestCase;
using SuiteEntity = Tcms.Repository.Persistence.Suite;
using StepEntity = Tcms.Repository.Persistence.TestStep;
using StepView = Tcms.Http.Contract.TestStep;
using FlakeEntity = Tcms.Repository.Persistence.CaseFlake;
using FlakeView = Tcms.Http.Contract.CaseFlake;
using DocLinkEntity = Tcms.Repository.Persistence.CaseDocLink;
using DocLinkView = Tcms.Http.Contract.DocLink;
using AttachmentEntity = Tcms.Storage.Persistence.Attachment;
using AttachmentView = Tcms.Http.Contract.Attachment;

namespace Tcms.Repository.Cases;

/// <summary>
/// One whole case — the Java <c>CaseRenderer</c>: the summary plus the body, steps, conditions, flake record, attachments and
/// related documents. The list renders a summary per row; this is the same summary with the rest beside it, so the two cannot
/// disagree about a field they share.
/// </summary>
internal sealed class CaseRenderer(
    TcmsDbContext db,
    IProjectClassification classification,
    CaseSummaries summaries,
    CaseConditions conditions,
    CaseClassifications classifications,
    CaseOwners owners)
{
    public async Task<CaseView> RenderAsync(
        Guid companyId, Guid projectId, TestCaseRow row, IReadOnlyList<SuiteEntity> liveSuites, CancellationToken cancellationToken) =>
        await RenderAsync(
            companyId, row, liveSuites, await classification.VocabularyAsync(projectId, cancellationToken), cancellationToken);

    /// <summary>
    /// The case with a vocabulary the caller already read. A write validates against one answer to "what does this project offer" and
    /// renders from the same one: two reads a few lines apart would accept a value and then omit it from the response reporting the save.
    /// </summary>
    public async Task<CaseView> RenderAsync(
        Guid companyId,
        TestCaseRow row,
        IReadOnlyList<SuiteEntity> liveSuites,
        IReadOnlyList<ClassificationDimension> vocabularies,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(row);
        var summary = (await summaries.RenderAsync(companyId, [row], liveSuites, vocabularies, cancellationToken))[0];
        var automationTags = await db.Set<CaseAutomationTag>().AsNoTracking()
            .Where(tag => tag.CaseId == row.Id)
            .OrderBy(tag => tag.Tag)
            .Select(tag => tag.Tag)
            .ToListAsync(cancellationToken);
        var steps = await db.Set<StepEntity>().AsNoTracking()
            .Where(step => step.CaseId == row.Id)
            .OrderBy(step => step.Position).ThenBy(step => step.Id)
            .ToListAsync(cancellationToken);
        var resolved = await conditions.ForCaseAsync(row, liveSuites, cancellationToken);

        return new CaseView(
            attachments: await AttachmentsAsync(companyId, row, cancellationToken),
            automationKey: row.AutomationKey,
            automationStatus: summary.AutomationStatus,
            automationTags: automationTags,
            classificationValueIds: await classifications.LiveValueIdsOfAsync(row.Id, vocabularies, cancellationToken),
            createdBy: summary.CreatedBy,
            currentVersionNo: row.CurrentVersionNo,
            declinedPostconditions: resolved.DeclinedPostconditions,
            declinedPreconditions: resolved.DeclinedPreconditions,
            description: row.Description,
            estimatedDurationSec: row.EstimatedDurationSec,
            expectedOutcome: row.ExpectedOutcome,
            features: summary.Features,
            flake: await FlakeAsync(companyId, row.Id, cancellationToken),
            gherkinSource: steps.Count == 0 ? row.GherkinSource : null,
            healthSignals: summary.HealthSignals,
            id: summary.Id,
            importedFrom: row.ImportedPath is { } path && row.ImportedLine is { } line ? new ImportedFrom(line, path) : null,
            key: summary.Key,
            keySeq: summary.KeySeq,
            lastResult: summary.LastResult,
            lifecycleStatus: summary.LifecycleStatus,
            lockVersion: checked((int)row.LockVersion),
            notAutomatableReason: row.NotAutomatableReason,
            objective: row.Objective,
            owner: summary.Owner,
            postconditions: resolved.Postconditions,
            preconditions: resolved.Preconditions,
            priority: summary.Priority,
            relatedDocuments: await DocLinksAsync(row.Id, cancellationToken),
            severity: row.Severity is { } severity ? ContractEnum.Parse<Priority>(severity) : null,
            stepFormat: summary.StepFormat,
            steps: [.. steps.Select(StepOf)],
            suiteId: summary.SuiteId,
            suiteName: summary.SuiteName,
            tags: summary.Tags,
            testLevel: summary.TestLevel,
            testType: summary.TestType,
            title: summary.Title,
            updatedAt: summary.UpdatedAt);
    }

    private static StepView StepOf(StepEntity step) =>
        new(
            action: step.Action,
            dataTable: step.Datatable is { } table ? JsonSerializer.Deserialize<string[][]>(table) : null,
            docString: step.Docstring,
            expectedResult: step.ExpectedResult,
            id: step.Id,
            keyword: step.Keyword is { } keyword ? ContractEnum.Parse<StepKeyword>(keyword) : null,
            position: step.Position,
            testData: step.TestData);

    private async Task<FlakeView?> FlakeAsync(Guid companyId, Guid caseId, CancellationToken cancellationToken)
    {
        var flake = await db.Set<FlakeEntity>().AsNoTracking().FirstOrDefaultAsync(row => row.CaseId == caseId, cancellationToken);
        if (flake is null)
        {
            return null;
        }

        var people = await owners.ResolveAsync(companyId, [.. new[] { flake.QuarantinedBy }.OfType<Guid>()], cancellationToken);
        return new FlakeView(
            alternations: flake.Alternations,
            caseId: flake.CaseId,
            cells: flake.Cells,
            computedAt: Wire.Instant(flake.ComputedAt),
            executions: flake.Executions,
            flakeScore: flake.FlakeScore is { } score ? (double)score : null,
            lastAlternationAt: Wire.Instant(flake.LastAlternationAt),
            quarantined: flake.Quarantined,
            quarantinedAt: Wire.Instant(flake.QuarantinedAt),
            quarantinedBy: people[flake.QuarantinedBy],
            quarantineReason: flake.QuarantineReason,
            transitions: flake.Transitions);
    }

    private async Task<IReadOnlyList<AttachmentView>> AttachmentsAsync(Guid companyId, TestCaseRow row, CancellationToken cancellationToken)
    {
        var found = await db.Set<AttachmentEntity>().AsNoTracking().OwnedBy(AttachmentOwner.Case, [row.Id]).ToListAsync(cancellationToken);
        if (found.Count == 0)
        {
            return [];
        }

        var people = await owners.ResolveAsync(companyId, [.. found.Select(file => file.CreatedBy).OfType<Guid>().Distinct()], cancellationToken);
        return
        [
            .. found.Select(file => new AttachmentView(
                contentType: file.ContentType,
                filename: file.Filename,
                id: file.Id,
                sizeBytes: file.SizeBytes,
                uploadedAt: Wire.Instant(file.CreatedAt),
                uploadedBy: people[file.CreatedBy],
                url: $"/api/v1/projects/{row.ProjectId:D}/cases/{row.Id:D}/attachments/{file.Id:D}/content")),
        ];
    }

    /// <summary>The links a case shows; a tracker issue link is the integration module's and never renders here.</summary>
    private async Task<IReadOnlyList<DocLinkView>> DocLinksAsync(Guid caseId, CancellationToken cancellationToken)
    {
        var links = await db.Set<DocLinkEntity>().AsNoTracking()
            .Where(link => link.CaseId == caseId && link.TargetKind != "EXTERNAL_ISSUE")
            .OrderBy(link => link.TargetKind).ThenBy(link => link.PageKey).ThenBy(link => link.BlockId)
            .ThenBy(link => link.ExternalPath).ThenBy(link => link.ExternalUrl).ThenBy(link => link.Id)
            .ToListAsync(cancellationToken);
        return
        [
            .. links.Select(link => new DocLinkView(
                blockExcerpt: link.BlockExcerpt,
                blockId: link.BlockId,
                externalCommitSha: link.ExternalCommitSha,
                externalLineEnd: link.ExternalLineEnd,
                externalLineStart: link.ExternalLineStart,
                externalPath: link.ExternalPath,
                externalRepo: link.ExternalRepo,
                externalUrl: link.ExternalUrl,
                id: link.Id,
                pageId: link.PageId,
                pageKey: link.PageKey,
                pageTitle: link.PageTitle,
                relationship: ContractEnum.Parse<DocLinkRelationship>(link.Relationship),
                stale: link.Stale,
                targetKind: ContractEnum.Parse<DocLinkTargetKind>(link.TargetKind))),
        ];
    }
}
