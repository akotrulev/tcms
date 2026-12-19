using System.Globalization;
using System.Text;
using Tcms.Server.Verbs;

namespace Tcms.Server.Seeding;

/// <summary>
/// What a seed run did, in the shape an operator reads at the end of it (the Java <c>DemoSeedReport</c>). Accumulated as the run
/// goes, one company after another.
/// </summary>
public sealed class DemoSeedReport
{
    private readonly List<(string Company, List<string> Lines)> companies = [];
    private readonly List<string> credentials = [];
    private readonly List<string> notes = [];
    private readonly List<string> refusals = [];

    /// <summary>Every documented fixture element the run asked for and got.</summary>
    public bool IsComplete => refusals.Count == 0;

    public void Line(string company, string line)
    {
        var index = companies.FindIndex(entry => string.Equals(entry.Company, company, StringComparison.Ordinal));
        if (index < 0)
        {
            index = companies.Count;
            companies.Add((company, []));
        }

        companies[index].Lines.Add(line);
    }

    public void Credential(string email, string role, string company) => credentials.Add(Row(email, role, company));

    /// <summary>Something the operator should know that is not a created object: a skip, mostly.</summary>
    public void Note(string note) => notes.Add(note);

    /// <summary>
    /// A documented fixture element the run asked for and did not get. Only this makes the exit code non-zero: a note is a skip,
    /// a refusal is the run disagreeing with itself.
    /// </summary>
    /// <param name="element">A <see cref="DemoElement"/>, which the refusal is counted by.</param>
    public void Refusal(string element, string refusal)
    {
        refusals.Add(refusal);
        OperatorTelemetry.SeedRefusals.Add(1, new KeyValuePair<string, object?>(OperatorTelemetry.Element, element));
    }

    public string Render()
    {
        var output = new StringBuilder("\nSeeded demo data\n================\n");
        foreach (var (company, lines) in companies)
        {
            output.Append('\n').Append(company).Append('\n');
            Indented(output, lines);
        }

        Section(output, "Notes", notes);
        Section(output, "Refusals — this fixture is INCOMPLETE", refusals);
        output.Append("\nSign in with any of these — the password is the same for all of them.\n\n");
        output.Append(Row("EMAIL", "ROLE", "COMPANY")).Append('\n');
        foreach (var credential in credentials)
        {
            output.Append(credential).Append('\n');
        }

        output.Append("\n  password: ").Append(DemoSeedPlan.Password).Append('\n');
        return output.ToString();
    }

    private static string Row(string email, string role, string company) =>
        string.Create(CultureInfo.InvariantCulture, $"  {email,-28} {role,-18} {company}");

    private static void Section(StringBuilder output, string title, List<string> lines)
    {
        if (lines.Count == 0)
        {
            return;
        }

        output.Append('\n').Append(title).Append('\n');
        Indented(output, lines);
    }

    private static void Indented(StringBuilder output, List<string> lines)
    {
        foreach (var line in lines)
        {
            output.Append("  ").Append(line).Append('\n');
        }
    }
}
