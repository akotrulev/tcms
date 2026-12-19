namespace Tcms.IntegrationTests.Harness;

/// <summary>The migrator's journal table: who owns it (who created it) and how many scripts it holds.</summary>
public sealed record JournalState(string Owner, long Scripts);
