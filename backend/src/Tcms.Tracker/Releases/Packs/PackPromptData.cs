using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases.Packs;

/// <summary>Everything one part's prompt is built from.</summary>
/// <param name="WebAddress">The web app's configured public address.</param>
/// <param name="TestProcedure">The stack's own procedure, or null for the built-in one.</param>
/// <param name="Pack">The part as it is read. The prompt takes its issues and note, never the text of an entry.</param>
/// <param name="SoFar">What the part's runbook and runs hold. The prompt takes counts and keys, never a test's text.</param>
internal sealed record PackPromptData(
    Uri WebAddress, Guid ProjectId, string ProjectName, string? TestProcedure, ReleasePack Pack, RunbookSoFar SoFar);
