namespace Tcms.Documentation;

/// <summary>A write's outcome as its span records it.</summary>
internal interface IWriteOutcome
{
    /// <summary>The span's <c>outcome</c>.</summary>
    string Name { get; }
}
