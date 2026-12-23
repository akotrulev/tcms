using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases.Runbooks;

/// <summary>One test a run takes, as its current text says it.</summary>
internal sealed record LiveRunbookTest(Guid Id, string Key, string Title, string Body, IReadOnlyList<CarriedCheck> Carries);
