using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Tcms.Http.Telemetry;
using Tcms.Repository.Features;
using Tcms.Repository.Suites;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using CaseView = Tcms.Http.Contract.TestCase;
using TestCaseRow = Tcms.Repository.Persistence.TestCase;

namespace Tcms.Repository.Cases;

/// <summary>
/// One whole case, behind both path segments as gates — the Java <c>CaseDetailService</c>. The 404 covers three failures
/// alike: an unreachable project, a case that does not exist, and a case in another project of the company. Telling them apart
/// turns <c>/projects/{granted}/cases/{id}</c> into a probe for case ids elsewhere in the company. <c>caseId</c> is a UUID and
/// never a display key: <c>TC-1</c> is company-scoped, and so guessable.
/// </summary>
internal sealed class CaseDetailService(TcmsDbContext db, ProjectScope scope, CaseRenderer renderer, ConditionLibrary library, ICompanyContext company)
{
    public async Task<CaseView?> FindOneAsync(Guid userId, Guid projectId, Guid caseId, CancellationToken cancellationToken)
    {
        var companyId = company.CompanyId ?? throw new CompanyContextMissingException();
        if (!await scope.IsVisibleAsync(userId, projectId, cancellationToken))
        {
            return null;
        }

        var row = await LiveInProjectAsync(db, projectId, caseId, cancellationToken);
        return row is null
            ? null
            : await renderer.RenderAsync(companyId, projectId, row, await LiveSuites.OfProjectAsync(db, projectId, cancellationToken), cancellationToken);
    }

    /// <summary>
    /// The rows pasted Gherkin text would become, or null when the caller may not see the project. Nothing is persisted and nothing is looked up:
    /// the project is resolved to answer "may this caller see it" and then discarded, so the same text can be pasted repeatedly with no effect.
    /// </summary>
    /// <exception cref="GherkinSyntaxException">The text will not parse; the endpoint turns it into the 400 with the line on it.</exception>
    public async Task<GherkinParsed?> ParseGherkinAsync(Guid userId, Guid projectId, string text, CancellationToken cancellationToken)
    {
        if (!await scope.IsVisibleAsync(userId, projectId, cancellationToken))
        {
            return null;
        }

        using var activity = RepositoryTelemetry.Source.StartActivity(RepositoryTelemetry.GherkinParseSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, company.CompanyId);
        activity?.SetTag(TelemetryAttributes.ProjectId, projectId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        try
        {
            var parsed = GherkinScenarios.Parse(text);
            activity?.SetTag(TelemetryAttributes.Outcome, "parsed");
            return parsed;
        }
        catch (GherkinSyntaxException refused)
        {
            // A person's text that does not parse is the ordinary case and not a fault: the span carries which refusal, never the text.
            activity?.SetTag(TelemetryAttributes.Outcome, refused.Type);
            throw;
        }
    }

    /// <summary>
    /// The <c>.feature</c> text an unsaved case would render as — <see cref="ParseGherkinAsync"/>'s inverse — or null when the caller may not see the
    /// project. Two lookups are the only reason this is not a pure function: the <c>Feature:</c> line is the suite's name and the <c>Background:</c>
    /// block is the bodies of the conditions the request names by id, neither of which the editor holds. Ids that name nothing live are skipped
    /// rather than refused: a render is a view, and answering 400 would leave an author unable to see the case they are being told is wrong.
    /// </summary>
    public async Task<string?> RenderGherkinAsync(Guid userId, Guid projectId, CaseRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!await scope.IsVisibleAsync(userId, projectId, cancellationToken))
        {
            return null;
        }

        var featureName = request.SuiteId is { } suiteId
            ? await db.Set<Persistence.Suite>().AsNoTracking()
                .Where(suite => suite.Id == suiteId && suite.ProjectId == projectId && suite.DeletedAt == null)
                .Select(suite => suite.Name)
                .FirstOrDefaultAsync(cancellationToken)
            : null;

        // One round trip whatever the case's size, for both lists.
        var named = (request.Preconditions ?? []).Concat(request.Postconditions ?? [])
            .Select(attachment => attachment?.ConditionId).OfType<Guid>().Distinct().ToList();
        var bodies = (await library.LiveByIdsAsync(named, cancellationToken))
            .ToDictionary(found => found.Key, found => (IReadOnlyList<string>)(JsonSerializer.Deserialize<string[]>(found.Value.Body) ?? []));

        return GherkinScenarios.RenderInput(
            featureName,
            request.Title,
            request.Objective,
            [.. (request.AutomationTags ?? []).OfType<string>()],
            [.. (request.Steps ?? []).OfType<StepRequest>().Select(StepOf)],
            Resolve(request.Preconditions, bodies),
            Resolve(request.Postconditions, bodies));
    }

    private static GherkinStep StepOf(StepRequest step) =>
        new(step.Keyword, step.Action ?? string.Empty, step.TestData, step.ExpectedResult, step.DocString, step.DataTable?.Select(row => (IReadOnlyList<string>)[.. (row ?? []).Select(cell => cell ?? string.Empty)]).ToList());

    /// <summary>One list of attachments as bodies, in the author's order: an inline body is its own answer, a library reference resolves through the map, and neither contributes nothing.</summary>
    private static List<IReadOnlyList<string>> Resolve(IReadOnlyList<ConditionRefBody?>? attachments, IReadOnlyDictionary<Guid, IReadOnlyList<string>> library)
    {
        var resolved = new List<IReadOnlyList<string>>();
        foreach (var attachment in attachments ?? [])
        {
            if (attachment?.InlineBody is { Count: > 0 } inline)
            {
                resolved.Add(inline);
            }
            else if (attachment?.ConditionId is { } id && library.TryGetValue(id, out var body))
            {
                resolved.Add(body);
            }
        }

        return resolved;
    }

    /// <summary>The case, when it is live and in this project: the project predicate is what stops a two-segment path reading another project's case.</summary>
    internal static Task<TestCaseRow?> LiveInProjectAsync(TcmsDbContext db, Guid projectId, Guid caseId, CancellationToken cancellationToken) =>
        db.Set<TestCaseRow>().AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == caseId && row.ProjectId == projectId && row.DeletedAt == null, cancellationToken);
}
