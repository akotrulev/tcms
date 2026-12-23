namespace Tcms.Tracker.Releases.Runbooks;

/// <summary><c>RunbookTestInput</c> as bound: the whole test, so an absent list is empty and an absent flag is off.</summary>
internal sealed record RunbookTestBody(
    string? Title,
    string? Body,
    IReadOnlyList<CarriedCheckBody?>? Carries,
    IReadOnlyList<string?>? CaseKeys,
    Guid? StackId,
    bool? EveryRun,
    bool? Retired,
    Guid? Replaces);
