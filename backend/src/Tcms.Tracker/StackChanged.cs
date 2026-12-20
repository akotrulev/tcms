using Tcms.Tenancy;

namespace Tcms.Tracker;

/// <summary>
/// The event a stack write raises, in its transaction (plan 036): what moved and in which project. Later features (the cut, the
/// repository hint) read it; the member names are a wire format.
/// </summary>
/// <param name="Change">One of <c>created</c>, <c>renamed</c>, <c>moved</c>, <c>archived</c>, <c>unarchived</c>, <c>deleted</c>.</param>
internal sealed record StackChanged(Guid CompanyId, Guid ProjectId, Guid StackId, string Change) : ICompanyScopedEvent
{
    public const string EventType = "tracker.stack_changed";

    public const string Aggregate = "stack";
}
