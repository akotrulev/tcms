using TestExecutionRow = Tcms.Execution.Persistence.TestExecution;
using TestRunRow = Tcms.Execution.Persistence.TestRun;

namespace Tcms.Execution.Executions;

/// <summary>An execution reached through its live run. The execution is tracked; the run is not.</summary>
internal sealed record ExecutionTarget(TestRunRow Run, TestExecutionRow Execution);
