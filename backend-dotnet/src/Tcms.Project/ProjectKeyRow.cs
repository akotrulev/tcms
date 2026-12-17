namespace Tcms.Project;

/// <summary>What the key allocation's <c>RETURNING</c> answers, aliased to these names.</summary>
internal sealed record ProjectKeyRow(string Prefix, long FirstValue);
