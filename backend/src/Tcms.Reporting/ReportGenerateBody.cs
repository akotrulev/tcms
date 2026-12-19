using System.Text.Json;

namespace Tcms.Reporting;

/// <summary>
/// <c>POST /projects/{projectId}/reports/generate</c>'s body. <c>format</c> and <c>type</c> stay text so the refusal names what
/// this server has; absent <c>parameters</c> is <see cref="JsonValueKind.Undefined"/>, and a sent <c>null</c> is refused.
/// </summary>
internal sealed record ReportGenerateBody(Guid? DefinitionId, string? Type, string? Format, JsonElement Parameters);
