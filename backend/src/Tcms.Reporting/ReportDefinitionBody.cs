using System.Text.Json;

namespace Tcms.Reporting;

/// <summary>
/// <c>POST /projects/{projectId}/reports</c>'s body. The contract's <c>ReportDefinitionInput</c> cannot tell an absent
/// <c>parameters</c> (saved as <c>{}</c>) from a sent <c>null</c> (refused): here absent is <see cref="JsonValueKind.Undefined"/>.
/// </summary>
internal sealed record ReportDefinitionBody(string? Type, string? Name, JsonElement Parameters);
