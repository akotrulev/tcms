using Npgsql;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Schema;

/// <summary>
/// The scope-shape triggers: <c>role.scope</c> agrees with the grant's shape — a COMPANY role names no project,
/// a SYSTEM role never sits in <c>role_assignment</c>, and <c>instance_role_assignment</c> holds SYSTEM roles only.
/// Ported from <c>backend/src/test/java/com/tcms/schema/RoleScopeShapeTest.java</c>.
/// </summary>
[TestFixture]
[Category("DotnetOnly")]
public sealed class RoleScopeShapeTests : DotnetOnlyTest
{
    private static readonly Guid InstanceAdmin = Guid.Parse("10000000-0000-4000-8000-000000000001");
    private static readonly Guid CompanyAdmin = Guid.Parse("10000000-0000-4000-8000-000000000002");
    private static readonly Guid TestLead = Guid.Parse("10000000-0000-4000-8000-000000000003");
    private static readonly Guid TestEngineer = Guid.Parse("10000000-0000-4000-8000-000000000004");

    private const string Grant =
        "INSERT INTO role_assignment (id, company_id, role_id, user_id, project_id) VALUES (@id, @company, @role, @user, @project)";

    private const string GrantInstanceWide =
        "INSERT INTO instance_role_assignment (id, role_id, user_id) VALUES (@id, @role, @user)";

    private Guid company;
    private Guid project;
    private Guid user;
    private SqlSession? session;

    private SqlSession Session => session ?? throw new InvalidOperationException("SetUp has not opened the session.");

    [SetUp]
    public async Task SeedAUserInACompanyWithAProject()
    {
        company = await Seed.CompanyAsync(Cancellation);
        project = await Seed.ProjectAsync(company, "SCP", Cancellation);
        user = await Seed.UserAsync(Cancellation);
        session = await SqlSession.AppInCompanyAsync(Connections, company, Cancellation);
    }

    [TearDown]
    public async Task CloseTheSession()
    {
        await Session.DisposeAsync();
    }

    [Test]
    public void Should_RefuseTheGrant_When_ACompanyRoleNamesAProject()
    {
        var refusal = Assert.CatchAsync<PostgresException>(() => Session.ExecuteAsync(
            Grant, Cancellation, ("id", Ids.NewId()), ("company", company), ("role", CompanyAdmin), ("user", user), ("project", project)));

        Assert.That(refusal.Message, Does.Contain("COMPANY-scope"), "the evaluator would read its keys as project permissions and trip the override switch");
    }

    [Test]
    public void Should_RefuseTheGrant_When_ASystemRoleIsGrantedCompanyWide()
    {
        var refusal = Assert.CatchAsync<PostgresException>(() => Session.ExecuteAsync(
            Grant, Cancellation, ("id", Ids.NewId()), ("company", company), ("role", InstanceAdmin), ("user", user), ("project", DBNull.Value)));

        Assert.That(refusal.Message, Does.Contain("SYSTEM-scope"), "instance-wide powers scoped to one company is a tier the model does not have");
    }

    [Test]
    public void Should_RefuseTheGrant_When_ASystemRoleIsGrantedOnAProject()
    {
        var refusal = Assert.CatchAsync<PostgresException>(() => Session.ExecuteAsync(
            Grant, Cancellation, ("id", Ids.NewId()), ("company", company), ("role", InstanceAdmin), ("user", user), ("project", project)));

        Assert.That(refusal.Message, Does.Contain("SYSTEM-scope"));
    }

    [Test]
    public async Task Should_RefuseTheGrant_When_ANonSystemRoleIsGrantedInstanceWide()
    {
        await using var owner = await SqlSession.OwnerAsync(Connections, Cancellation);

        var refusal = Assert.CatchAsync<PostgresException>(() => owner.ExecuteAsync(GrantInstanceWide, Cancellation, ("id", Ids.NewId()), ("role", TestLead), ("user", user)));

        Assert.That(refusal.Message, Does.Contain("SYSTEM grants only"), "it would be an instance-wide grant of a project role's keys");
    }

    [Test]
    public async Task Should_InsertEveryLegalShape_When_RoleAndScopeAgree()
    {
        var secondUser = await Seed.UserAsync(Cancellation);
        await using var owner = await SqlSession.OwnerAsync(Connections, Cancellation);

        await Session.ExecuteAsync(
            Grant, Cancellation, ("id", Ids.NewId()), ("company", company), ("role", TestLead), ("user", user), ("project", project));
        await Session.ExecuteAsync(
            Grant, Cancellation, ("id", Ids.NewId()), ("company", company), ("role", TestEngineer), ("user", user), ("project", DBNull.Value));
        await Session.ExecuteAsync(
            Grant, Cancellation, ("id", Ids.NewId()), ("company", company), ("role", CompanyAdmin), ("user", user), ("project", DBNull.Value));
        await owner.ExecuteAsync(GrantInstanceWide, Cancellation, ("id", Ids.NewId()), ("role", InstanceAdmin), ("user", secondUser));
        var grants = await Session.SingleAsync<long>("SELECT count(*) FROM role_assignment WHERE user_id = @user", Cancellation, ("user", user));
        var instanceGrants = await owner.SingleAsync<long>(
            "SELECT count(*) FROM instance_role_assignment WHERE user_id = @user", Cancellation, ("user", secondUser));

        Assert.Multiple(() =>
        {
            Assert.That(grants, Is.EqualTo(3), $"user {user}'s three company and project grants");
            Assert.That(instanceGrants, Is.EqualTo(1), $"user {secondUser}'s SYSTEM grant");
        });
    }
}
