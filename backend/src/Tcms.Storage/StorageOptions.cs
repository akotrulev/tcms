namespace Tcms.Storage;

/// <summary>
/// The three blob roots and the upload limits — the Java <c>tcms.storage.*</c> and <c>spring.servlet.multipart</c>,
/// bound from <see cref="SectionName"/> and refused on start by <see cref="StorageOptionsValidator"/>. The root
/// defaults are the Java <c>application.yml</c>'s and the directories the image creates, owned by UID 10001.
/// </summary>
/// <remarks>
/// <para><b>Evidence</b> is stateful and backup-critical: losing it loses every screenshot behind every failed result,
/// and the rows survive to render attachments that all 404. <b>Reports</b> is regenerable from <c>execution_fact</c>.
/// <b>Raw reports</b> is the verbatim CI upload — not regenerable, not the proof behind a verdict, and the highest
/// write rate in the product. Three retention and loss profiles, so three roots; a deployment may point them at one
/// volume.</para>
/// <para>Uploads proxy through the API, because a filesystem cannot sign a URL, so the two limits are all that stands
/// between one caller and the disk the instance shares.</para>
/// </remarks>
public sealed class StorageOptions
{
    public const string SectionName = "Storage";

    private const long MiB = 1024 * 1024;

    public StorageRootOptions Evidence { get; set; } = new() { Root = "/var/lib/tcms/evidence" };

    public StorageRootOptions Reports { get; set; } = new() { Root = "/var/lib/tcms/reports" };

    public StorageRootOptions RawReports { get; set; } = new() { Root = "/var/lib/tcms/raw-reports" };

    /// <summary>
    /// The largest file one upload may carry: a screen recording fits, anything larger is a link (plan 035).
    /// </summary>
    public long MaxFileBytes { get; set; } = 100 * MiB;

    /// <summary>
    /// The largest multipart request. Deliberately larger than <see cref="MaxFileBytes"/>, never equal: the envelope
    /// also carries the caption and step-id parts and their headers, so an exactly-100 MB file with a caption would
    /// otherwise be refused for a reason that names the file.
    /// </summary>
    public long MaxRequestBytes { get; set; } = 105 * MiB;

    /// <summary>The disk floor: the percentage of a volume that uploads are to leave free.</summary>
    public int MinFreePercent { get; set; } = 5;

    /// <summary>The percentage free at which a volume is reported as filling up.</summary>
    public int WarnFreePercent { get; set; } = 10;
}
