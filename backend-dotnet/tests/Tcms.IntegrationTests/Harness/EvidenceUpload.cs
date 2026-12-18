namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// One evidence upload as the multipart request sends it: the file part's name, type and bytes, and the two optional form
/// fields. <see cref="Text"/> and <see cref="Image"/> are the shapes the execution tests send.
/// </summary>
public sealed record EvidenceUpload(string Filename, string ContentType, byte[] Content)
{
    public string? Caption { get; init; }

    public Guid? StepId { get; init; }

    public static EvidenceUpload Image(string filename) => new(filename, "image/png", [1, 2, 3]);

    public static EvidenceUpload Text(string filename, string content) =>
        new(filename, "text/plain", System.Text.Encoding.UTF8.GetBytes(content));
}
