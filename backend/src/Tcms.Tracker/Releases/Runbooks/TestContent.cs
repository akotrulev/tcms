namespace Tcms.Tracker.Releases.Runbooks;

/// <summary>A test ready to be stored, but for what it names, which the project has still to be asked about.</summary>
/// <param name="Replaces">The revision the caller read; null on an add, which reads none.</param>
internal sealed record TestContent(
    string Title,
    string Body,
    IReadOnlyList<CarryContent> Carries,
    IReadOnlyList<string> CaseKeys,
    Guid? StackId,
    bool EveryRun,
    bool Retired,
    Guid? Replaces);
