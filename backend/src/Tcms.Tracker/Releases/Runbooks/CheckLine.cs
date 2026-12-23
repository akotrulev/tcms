namespace Tcms.Tracker.Releases.Runbooks;

/// <summary>One condition of a sheet entry: its name, and the line without its list marker and checkbox.</summary>
internal sealed record CheckLine(string CheckId, string Text);
