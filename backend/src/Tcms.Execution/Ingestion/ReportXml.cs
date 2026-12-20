using System.Xml;
using System.Xml.Linq;

namespace Tcms.Execution.Ingestion;

/// <summary>
/// The only XML parse of a posted report — the Java <c>ReportXml</c> (plan 028 D2). A DTD is refused, so no entity is ever
/// declared or resolved: a DOCTYPE is a malformed report, never an empty one. Elements are matched by local name. The declared
/// encoding is not read: the report arrives as decoded text.
/// </summary>
internal static class ReportXml
{
    private const string Unreadable = "That report could not be read as XML.";

    public static XDocument Parse(string report)
    {
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
        using var text = new StringReader(report.TrimStart('\uFEFF'));
        using var reader = XmlReader.Create(text, settings);
        try
        {
            return XDocument.Load(reader, LoadOptions.PreserveWhitespace);
        }
        catch (XmlException cause)
        {
            throw new MalformedReportException(Unreadable, cause);
        }
    }

    /// <summary>Every <paramref name="tag"/> element anywhere in the document, in document order.</summary>
    public static IEnumerable<XElement> Named(this XDocument document, string tag) =>
        document.Descendants().Where(element => element.Name.LocalName == tag);

    /// <summary>The direct children only: a nested suite's failure is not its parent's.</summary>
    public static IEnumerable<XElement> ChildrenNamed(this XElement parent, string tag) =>
        parent.Elements().Where(element => element.Name.LocalName == tag);

    /// <summary>The attribute's value, trimmed; null when absent or blank.</summary>
    public static string? Text(this XElement element, string attribute) =>
        ReportText.TrimToNull(element.Attribute(attribute)?.Value);

    /// <summary>The <c>message</c> attribute, the text content, or both: runners disagree about where the assertion goes.</summary>
    public static string? Message(this XElement element)
    {
        var attribute = element.Text("message");
        var body = ReportText.TrimToNull(element.Value);
        if (attribute is null)
        {
            return body;
        }

        return body is null || body.StartsWith(attribute, StringComparison.Ordinal) ? attribute : attribute + "\n" + body;
    }
}
