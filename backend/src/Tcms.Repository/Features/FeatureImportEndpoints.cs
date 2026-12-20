using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;

namespace Tcms.Repository.Features;

/// <summary><c>POST /projects/{projectId}/feature-imports</c>, the Java <c>FeatureImportController</c>.</summary>
public static class FeatureImportEndpoints
{
    internal const string Route = "/projects/{projectId:guid}/feature-imports";

    public static RouteGroupBuilder MapFeatureImportEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapPost(Route, RunAsync);
        return api;
    }

    /// <summary>
    /// The plan, in either mode, as a 200: a preview is not a creation, and an apply's result is the plan that was executed and not a resource at a
    /// new URL. A refused row is in the plan, never a status. The request's own shape is checked before the project is looked up, so a caller with no
    /// grant who sends no <c>mode</c> hears about the mode first, as the Java controller did.
    /// </summary>
    internal static async Task<IResult> RunAsync(
        Guid projectId, JsonElement body, HttpContext http, FeatureImportService imports, CancellationToken cancellationToken)
    {
        ImportInput? request;
        try
        {
            request = ImportInput.From(new PatchBody(body).As<FeatureImportBody>());
        }
        catch (MalformedBodyException)
        {
            return Unreadable();
        }

        // Both the absent case and an unknown value: the Java bound the enums, so a value that is neither member was Spring's 400 and an absent one
        // was this one, and the caller's remedy is the same sentence.
        if (request is null)
        {
            return Unreadable();
        }

        return Respond(await imports.RunAsync(http.User.UserId(), projectId, request, cancellationToken));
    }

    /// <summary>The one place an outcome becomes a status: exhaustive over the sealed family, so a new outcome is a compile-visible decision.</summary>
    internal static IResult Respond(ImportOutcome outcome) =>
        outcome switch
        {
            ImportOutcome.NotFound => Results.NotFound(),
            ImportOutcome.Invalid invalid => ProblemResults.BadRequest(
                "That import request could not be accepted", "Correct the fields below and send it again.", invalid.Errors),
            ImportOutcome.Raced raced => raced.Condition
                ? ProblemResults.Conflict(
                    "A Background step was created by somebody else",
                    "Another import created the same Background step while this one ran. Nothing was written; send it again.")
                : ProblemResults.Conflict(
                    "That key was taken",
                    "Another writer took one of these automation keys while this import ran. Nothing was written; preview it again to see which."),
            ImportOutcome.Planned planned => Results.Ok(planned.Plan),
            _ => throw new InvalidOperationException("Unmapped feature import outcome."),
        };

    private static ProblemResult Unreadable() =>
        ProblemResults.BadRequest(
            "That request could not be read",
            "Send both mode and onExisting.",
            new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
            {
                ["mode"] = ["Send PREVIEW or APPLY."],
                ["onExisting"] = ["Send SKIP or UPDATE."],
            });
}
