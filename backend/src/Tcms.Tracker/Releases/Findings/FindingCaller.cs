namespace Tcms.Tracker.Releases.Findings;

/// <summary>Which credential an operation on a finding takes, asked before the permission.</summary>
internal enum FindingCaller
{
    Anyone,

    /// <summary>A person, or their own assistant.</summary>
    Tester,

    /// <summary>A signed-in session.</summary>
    Person,
}
