namespace Tcms.IntegrationTests.Acceptance.Findings;

/// <summary>
/// The issues of TD2's project <c>FI</c> under the keys the project gave. In the cut release: <paramref name="Story"/> (<c>FI-12</c>, with
/// its task <paramref name="Task"/> and, staged by SQL, the bug <paramref name="UncountedBug"/>), <paramref name="Bug"/> (<c>FI-14</c>)
/// and <paramref name="Receipt"/> (<c>FI-16</c>, no epic). Outside it: <paramref name="Epic"/> (<c>FI-10</c>), <paramref name="Slow"/>
/// (<c>FI-20</c>), <paramref name="Skipped"/> (<c>FI-21</c>), <paramref name="Banner"/> (<c>FI-22</c>, Done) and
/// <paramref name="Export"/> (<c>FI-23</c>).
/// </summary>
public sealed record LogFindingShop(
    Guid Accounts,
    string Epic,
    string Story,
    string Task,
    string Bug,
    string UncountedBug,
    string Receipt,
    string Slow,
    string Skipped,
    string Banner,
    string Export)
{
    /// <summary>The cases' <c>FI-999</c>: a key of the project that no issue holds.</summary>
    public string Unknown => $"{Story[..Story.LastIndexOf('-')]}-999";
}
