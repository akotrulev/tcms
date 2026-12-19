using System.Buffers;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Net.Http.Headers;
using Tcms.Http;
using Tcms.Repository.Features;

namespace Tcms.Repository.Cases;

public static partial class CaseEndpoints
{
    private const string PlainText = "text/plain";

    private static void MapGherkin(RouteGroupBuilder api)
    {
        api.MapPost(Cases + "/parse-gherkin", ParseGherkinAsync);
        api.MapPost(Cases + "/render-gherkin", RenderGherkinAsync);
        api.MapGet(Cases + "/{caseId:guid}/feature", FeatureAsync);
    }

    /// <summary>
    /// Pasted Gherkin text, read as the rows the editor shows, and <strong>nothing is stored</strong>. A POST because the payload is a scenario of up
    /// to 256 KiB that a query string cannot carry; the resource is the answer, so there is no <c>Location</c> and no 201. It takes the READ gate and no
    /// write permission. The body is read by hand (<c>text/plain</c>, no model binding), bounded to the cap plus one byte, and BEFORE the gate: the
    /// size is a property of the request and a 413 says nothing about the project. The four refusals are four because each names a different next
    /// action (edit the line, expand the Outline, paste one scenario, or write something), and none of them is a 500.
    /// </summary>
    internal static async Task<IResult> ParseGherkinAsync(
        Guid projectId, HttpContext http, CaseDetailService detail, CancellationToken cancellationToken)
    {
        if (!MediaTypeHeaderValue.TryParse(http.Request.ContentType, out var type) || !type.MediaType.Equals(PlainText, StringComparison.OrdinalIgnoreCase))
        {
            // Without this the JSON document would be read as the scenario text.
            return ContainerProblems.For(StatusCodes.Status415UnsupportedMediaType);
        }

        if (await ReadPasteAsync(http.Request, cancellationToken) is not { } text)
        {
            return ProblemResults.PasteTooLarge();
        }

        try
        {
            return await detail.ParseGherkinAsync(http.User.UserId(), projectId, text, cancellationToken) is { } parsed
                ? Results.Ok(ContractOf(parsed))
                : Results.NotFound();
        }
        catch (GherkinSyntaxException refused)
        {
            return ProblemResults.Gherkin(refused.Type, refused.Title, refused.Message, refused.Line);
        }
    }

    /// <summary>
    /// The inverse of the paste: the case the editor holds, as <c>.feature</c> text. No <c>consumes</c> for text and no 400 of its own: there is
    /// nothing to parse, and a body that is not JSON is the framework's 415. The same cap and the same <c>payload-too-large</c> refusal as the paste,
    /// measured on the rendered document.
    /// </summary>
    internal static async Task<IResult> RenderGherkinAsync(
        Guid projectId, JsonElement body, HttpContext http, CaseDetailService detail, CancellationToken cancellationToken)
    {
        if (!TryRead(body, out var request, out _))
        {
            return Unreadable();
        }

        return await detail.RenderGherkinAsync(http.User.UserId(), projectId, request, cancellationToken) switch
        {
            null => Results.NotFound(),
            { } text when Encoding.UTF8.GetByteCount(text) > GherkinScenarios.MaxPasteBytes => ProblemResults.PasteTooLarge(),
            { } text => Results.Text(text, "text/plain; charset=utf-8", Encoding.UTF8),
        };
    }

    /// <summary>
    /// One case as canonical <c>.feature</c> text, served inline under the case's own key so a browser renders it and a save lands a file named after
    /// the case. A STRUCTURED case renders too, with <c>*</c>, and there is no 409. The same single 404 as the detail, which this is in another media type.
    /// </summary>
    internal static async Task<IResult> FeatureAsync(
        Guid projectId, Guid caseId, HttpContext http, CaseDetailService detail, CancellationToken cancellationToken)
    {
        if (await detail.FindOneAsync(http.User.UserId(), projectId, caseId, cancellationToken) is not { } found)
        {
            return Results.NotFound();
        }

        http.Response.Headers.ContentDisposition = $"inline; filename=\"{found.Key}.feature\"";
        return Results.Text(GherkinScenarios.Render(found), "text/plain; charset=utf-8", Encoding.UTF8);
    }

    /// <summary>The body, or null when it is over the paste cap. At most cap + 1 bytes are ever read, so a hostile body costs 256 KiB and not its length.</summary>
    private static async Task<string?> ReadPasteAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        if (request.ContentLength > GherkinScenarios.MaxPasteBytes)
        {
            return null;
        }

        var buffer = ArrayPool<byte>.Shared.Rent(GherkinScenarios.MaxPasteBytes + 1);
        try
        {
            var read = 0;
            while (read < GherkinScenarios.MaxPasteBytes + 1)
            {
                var received = await request.Body.ReadAsync(buffer.AsMemory(read, GherkinScenarios.MaxPasteBytes + 1 - read), cancellationToken);
                if (received == 0)
                {
                    break;
                }

                read += received;
            }

            return read > GherkinScenarios.MaxPasteBytes ? null : Encoding.UTF8.GetString(buffer, 0, read);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    internal static Http.Contract.GherkinParseResult ContractOf(GherkinParsed parsed)
    {
        ArgumentNullException.ThrowIfNull(parsed);
        return new Http.Contract.GherkinParseResult(
            [.. parsed.Background.Select(step => new Http.Contract.ParsedBackground(step.Body, step.Title))],
            parsed.Objective,
            [.. parsed.Steps.Select(step => new Http.Contract.TestStepInput(
                step.Action,
                step.DataTable,
                step.DocString,
                step.ExpectedResult,
                null,
                step.Keyword is { } keyword ? ContractEnum.Parse<Http.Contract.StepKeyword>(keyword) : null,
                step.TestData))],
            parsed.Tags,
            parsed.Title);
    }
}
