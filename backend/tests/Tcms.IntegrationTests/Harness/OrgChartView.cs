using System.Text.Json;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// One reader's <c>GET /org-chart</c>: the parsed <see cref="Chart"/> and the <see cref="Body"/> it came in. The Java
/// <c>OrgChartEndpointTest</c> asserted the disclosure boundary on the raw body (a name the server sends and nobody
/// renders has no field to read) and the contract's shape on the property names, so this keeps both.
/// </summary>
public sealed class OrgChartView(OrgChart chart, string body)
{
    public OrgChart Chart { get; } = chart;

    /// <summary>The response body exactly as served.</summary>
    public string Body { get; } = body;

    public IReadOnlyList<Guid> PersonIds => Chart.People.Select(person => person.Id).ToList();

    public IReadOnlyList<Guid> ColumnIds => Chart.Projects.Select(project => project.Id).ToList();

    /// <summary>The person row for <paramref name="userId"/>; fails the test when the chart has none.</summary>
    public OrgChartPerson Person(Guid userId) =>
        Chart.People.SingleOrDefault(person => person.Id == userId)
        ?? throw new AssertionException($"{userId} is not on this chart: {Body}");

    /// <summary>The project ids <paramref name="userId"/> has a cell on, in the served order.</summary>
    public IReadOnlyList<Guid> CellProjectIds(Guid userId) => Person(userId).Projects.Select(cell => cell.ProjectId).ToList();

    /// <summary><paramref name="userId"/>'s cell on <paramref name="projectId"/>; fails the test when there is none.</summary>
    public OrgChartAssignment Cell(Guid userId, Guid projectId) =>
        Person(userId).Projects.SingleOrDefault(cell => cell.ProjectId == projectId)
        ?? throw new AssertionException($"{userId} has no cell on {projectId}: {Body}");

    /// <summary>The permission keys the Gaps panel names on <paramref name="projectId"/>, in the served order.</summary>
    public IReadOnlyList<string> GapsOn(Guid projectId) =>
        Chart.Gaps.Where(gap => gap.ProjectId == projectId).Select(gap => gap.Permission).ToList();

    /// <summary>The project ids the Gaps panel names at all.</summary>
    public IReadOnlyList<Guid> GapProjectIds => Chart.Gaps.Select(gap => gap.ProjectId).Distinct().ToList();

    /// <summary>Every cell on the chart, counted across people.</summary>
    public int CellCount => Chart.People.Sum(person => person.Projects.Count);

    /// <summary>The top-level property names of the served document.</summary>
    public IReadOnlyList<string> PropertyNames() => NamesOf(document => document.RootElement);

    /// <summary>The property names of <paramref name="userId"/>'s row as served, nulls included.</summary>
    public IReadOnlyList<string> PersonPropertyNames(Guid userId) => NamesOf(document => PersonElement(document, userId));

    /// <summary>The property names of the first column as served.</summary>
    public IReadOnlyList<string> FirstColumnPropertyNames() =>
        NamesOf(document => document.RootElement.GetProperty("projects")[0]);

    /// <summary>The property names of <paramref name="userId"/>'s cell on <paramref name="projectId"/> as served.</summary>
    public IReadOnlyList<string> CellPropertyNames(Guid userId, Guid projectId) =>
        NamesOf(document => PersonElement(document, userId).GetProperty("projects").EnumerateArray()
            .Single(cell => cell.GetProperty("projectId").GetGuid() == projectId));

    private static JsonElement PersonElement(JsonDocument document, Guid userId) =>
        document.RootElement.GetProperty("people").EnumerateArray().Single(person => person.GetProperty("id").GetGuid() == userId);

    private List<string> NamesOf(Func<JsonDocument, JsonElement> select)
    {
        using var document = JsonDocument.Parse(Body);
        return select(document).EnumerateObject().Select(property => property.Name).ToList();
    }
}
