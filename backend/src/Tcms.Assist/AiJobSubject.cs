using System.Text.Json;

namespace Tcms.Assist;

/// <summary>What a kind writes its instructions from: the job's project and its input.</summary>
public sealed record AiJobSubject(Guid ProjectId, string ProjectName, JsonElement Input);
