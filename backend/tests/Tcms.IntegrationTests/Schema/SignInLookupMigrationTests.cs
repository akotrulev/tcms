using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Schema;

/// <summary>
/// V46 fills the sign-in lookups from the rows that existed before it, in every company. A row it missed is an account
/// or a provider that can no longer sign in.
/// </summary>
[TestFixture]
public sealed class SignInLookupMigrationTests : InProcessTest
{
    private ScratchDatabase? database;

    private ScratchDatabase Database => database ?? throw new InvalidOperationException("OneTimeSetUp has not created the database.");

    [OneTimeSetUp]
    public async Task MigrateTwoCompaniesAcrossV46()
    {
        database = await Postgres.CreateScratchDatabaseAsync($"tcms_v46_{Ids.NewId():N}", Cancellation);
        Database.MigrateTo(45, Cancellation);
        await using (var seed = await SqlSession.SuperuserAsync(Database, Cancellation))
        {
            await seed.ExecuteAsync(
                """
                INSERT INTO company (id, slug, display_name, status)
                VALUES (gen_random_uuid(), 'look-a', 'look-a', 'ACTIVE'), (gen_random_uuid(), 'look-b', 'look-b', 'SUSPENDED');
                INSERT INTO app_user (id, email, canonical_name, status) VALUES (gen_random_uuid(), 'both@acme.test', 'Both', 'ACTIVE');
                INSERT INTO company_membership (company_id, user_id, display_name, status)
                SELECT c.id, u.id, 'Both', 'ACTIVE' FROM company c JOIN app_user u ON u.email = 'both@acme.test' WHERE c.slug LIKE 'look-%';
                INSERT INTO identity_provider (id, company_id, key, kind, display_name, issuer_uri, client_id)
                SELECT gen_random_uuid(), c.id, 'sso', 'OIDC', 'SSO', 'https://issuer.acme.test', 'tcms' FROM company c WHERE c.slug LIKE 'look-%';
                INSERT INTO company_email_domain (id, company_id, domain)
                SELECT gen_random_uuid(), c.id, 'acme.test' FROM company c WHERE c.slug LIKE 'look-%';
                """,
                Cancellation);
        }

        Database.MigrateToLatest(Cancellation);
    }

    [OneTimeTearDown]
    public async Task DropTheDatabase()
    {
        await Database.DisposeAsync();
    }

    [TestCase("SELECT company_id, user_id FROM company_membership", "SELECT company_id, user_id FROM company_membership_lookup")]
    [TestCase("SELECT company_id, id FROM identity_provider", "SELECT company_id, provider_id FROM identity_provider_lookup")]
    [TestCase("SELECT company_id, domain FROM company_email_domain", "SELECT company_id, domain FROM company_email_domain_lookup")]
    public async Task Should_HoldEveryEarlierRow_When_V46Runs(string rows, string lookups)
    {
        await using var session = await SqlSession.SuperuserAsync(Database, Cancellation);

        var held = await session.SingleAsync<long>($"SELECT count(*) FROM ({lookups}) l", Cancellation);
        var missing = await session.SingleAsync<long>($"SELECT count(*) FROM ({rows} EXCEPT {lookups}) m", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(held, Is.EqualTo(2), "both companies, the suspended one too: it may be reactivated");
            Assert.That(missing, Is.Zero);
        });
    }
}
