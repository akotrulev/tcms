using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Storage;

namespace Tcms.Documentation.Artifacts;

/// <summary>The bytes of the register — the Java <c>ArtifactFileController</c>: the multipart registration and the download.</summary>
public static class ArtifactFileEndpoints
{
    private const string Register = "/projects/{projectId:guid}/artifacts";
    private const string ArtifactPart = "artifact";
    private const string NotRegistered = "The file could not be registered.";

    public static RouteGroupBuilder MapArtifactFileEndpoints(this RouteGroupBuilder api, StorageOptions limits)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapPost(Register + "/files", RegisterAsync).WithUploadLimits(limits);
        api.MapGet(Register + "/{artifactId:guid}/content", ContentAsync);
        return api;
    }

    /// <summary>Both parts are required before the gate is asked anything, as the Java binds them.</summary>
    internal static async Task<IResult> RegisterAsync(
        Guid projectId, HttpContext http, ArtifactWriteService writes, CancellationToken cancellationToken)
    {
        if (await UploadForm.ReadAsync(http.Request, cancellationToken) is not { } form)
        {
            DocumentationTelemetry.CountRefusedFile(DocumentationTelemetry.ArtifactOwner);
            return ProblemResults.PayloadTooLarge(
                "File too large",
                "Artifacts are limited to 100 MB. Register a smaller file, or add it as a link to where it is stored.");
        }

        if (await DescriptionOfAsync(form, cancellationToken) is not { } body)
        {
            return Refused(ArtifactPart, "Send the artifact's details as a JSON part.");
        }

        if (await UploadForm.FileOfAsync(form, cancellationToken) is not { } upload)
        {
            return Refused(UploadForm.FileField, "Choose a file to register.");
        }

        var outcome = await writes.CreateFileAsync(
            http.User.UserId(), projectId, body, upload, ArtifactEndpoints.KeyOf(http.Request), cancellationToken);
        return ArtifactEndpoints.Registered(projectId, outcome, NotRegistered);
    }

    /// <summary><c>attachment</c>: a registered document is saved, not rendered in the application's origin.</summary>
    internal static async Task<IResult> ContentAsync(
        Guid projectId, Guid artifactId, HttpContext http, ArtifactService register, CancellationToken cancellationToken) =>
        await register.OpenFileAsync(http.User.UserId(), projectId, artifactId, cancellationToken) is { } download
            ? Downloads.Serve(http, download, Downloads.Attachment)
            : Results.NotFound();

    /// <summary>
    /// The <c>artifact</c> part. A browser names a <c>Blob</c> part <c>blob</c>, which puts it among the files; a part with no filename
    /// is a form field. Null when there is none or it is not the JSON of a registration.
    /// </summary>
    internal static async Task<ArtifactFileBody?> DescriptionOfAsync(IFormCollection form, CancellationToken cancellationToken)
    {
        string json;
        if (form.Files.GetFile(ArtifactPart) is { } part)
        {
            using var reader = new StreamReader(part.OpenReadStream());
            json = await reader.ReadToEndAsync(cancellationToken);
        }
        else
        {
            json = form[ArtifactPart].ToString();
        }

        try
        {
            return JsonSerializer.Deserialize<ArtifactFileBody>(json, TcmsJson.Options);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static ProblemResult Refused(string field, string message)
    {
        DocumentationTelemetry.CountRefusedFile(DocumentationTelemetry.ArtifactOwner);
        return ArtifactEndpoints.Invalid(
            NotRegistered, new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal) { [field] = [message] });
    }
}
