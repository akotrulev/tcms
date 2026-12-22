using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Acceptance.Modules;

/// <summary>The base of the module-switch acceptance fixtures (plan 050 Q1): the seeder and the reads every one of them uses.</summary>
public abstract class ModulesTest : ApiTest
{
    protected static DbConnectionFactory Database => new(Suite.Postgres);

    protected static ModulesSeeder Seeder => new(Seed, Database, Ids, IssuedSessionAsync);

    /// <summary>Every company-owned table's rows of one company, as the superuser.</summary>
    protected static CompanySnapshot Snapshot => new(Suite.SuperuserConnectionString);

    protected static ModulesProbe Stored => new(Database);

    protected ModulesClient Modules(string token) => new(Api, token);

    protected AuditEventClient Audit(string token) => Api.AuditEvents(token);
}
