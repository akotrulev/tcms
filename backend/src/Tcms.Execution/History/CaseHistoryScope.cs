using System.Diagnostics.CodeAnalysis;

namespace Tcms.Execution.History;

/// <summary>What the client asked a case's timeline to cover. The member names are the query's values.</summary>
[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "The names are the wire values.")]
internal enum CaseHistoryScope
{
    CURRENT_VERSION,
    ALL_VERSIONS,
}
