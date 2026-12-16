namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Which physical connection a session is (<c>pg_backend_pid()</c>), and the company it carries —
/// <c>app.current_company</c>, with unset read as <c>''</c>.
/// </summary>
public sealed record ConnectionSession(int BackendPid, string Company);
