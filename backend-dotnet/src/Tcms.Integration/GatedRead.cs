namespace Tcms.Integration;

/// <summary>A gated read's answer: <see cref="Value"/> is null unless the gate allowed, and then only for a row that is not the project's.</summary>
internal sealed record GatedRead<T>(ProjectScope.Gate Gate, T? Value = null)
    where T : class;
