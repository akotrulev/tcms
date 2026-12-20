using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Acceptance.Media;

/// <summary>The reference a text holds for a file, <c>![name](attachment:&lt;id&gt;)</c> (plan 035 §2).</summary>
public static class MediaText
{
    public static string Reference(Attachment file)
    {
        ArgumentNullException.ThrowIfNull(file);
        return Reference(file.Id);
    }

    public static string Reference(Guid attachmentId) => $"![file](attachment:{attachmentId:D})";
}
