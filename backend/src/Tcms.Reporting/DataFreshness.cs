namespace Tcms.Reporting;

/// <summary>Where a report's numbers come from. The report type decides it; a caller cannot ask for it.</summary>
public enum DataFreshness
{
    /// <summary>Computed from the tables themselves, so the numbers are the database's at the moment of computation.</summary>
    Live,

    /// <summary>Computed from <c>execution_fact</c>, the projection the report job refreshes immediately before computing.</summary>
    Projected,
}
