using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Schema;

/// <summary>
/// The three questions sign-in asks before a company is known — an account's companies, a provider's company, a domain's
/// providers — visit only the companies that match, and the lookups they read (V46) follow the policed rows. Everything
/// runs as <c>tcms_app</c>, whose rights the triggers use.
/// </summary>
/// <remarks>
/// Cost is counted, not timed: how often the transaction scanned the policed table is how many companies it visited.
/// Before V46 that was every ACTIVE company on the instance.
/// </remarks>
[TestFixture]
public sealed class SignInLookupTests : InProcessTest
{
    private const string CompaniesForUser = "SELECT count(*) FROM tcms_companies_for_user(@key::uuid)";
    private const string ProviderById = "SELECT count(*) FROM tcms_resolve_identity_provider(@key::uuid)";
    private const string ProvidersForDomain = "SELECT count(*) FROM tcms_resolve_providers_for_domain(@key)";

    private Guid company;
    private Guid user;
    private Guid provider;
    private string domain = string.Empty;

    [SetUp]
    public async Task SeedACompanyThatSignsInEveryWay()
    {
        company = await Seed.CompanyAsync(Cancellation);
        await Seed.CompanyAsync(Cancellation);
        user = Ids.NewId();
        provider = Ids.NewId();
        domain = $"d{Ids.NewId():N}.test";
        await using var app = await SqlSession.AppInCompanyAsync(Connections, company, Cancellation);
        await app.ExecuteAsync(
            """
            INSERT INTO app_user (id, email, canonical_name, status) VALUES (@user, @email, 'Lookup', 'ACTIVE');
            INSERT INTO company_membership (company_id, user_id, display_name, status) VALUES (@company, @user, 'Lookup', 'ACTIVE');
            INSERT INTO identity_provider (id, company_id, key, kind, display_name, issuer_uri, client_id, enabled)
            VALUES (@provider, @company, 'lookup', 'OIDC', 'Lookup', 'https://issuer.acme.test', 'tcms', true);
            INSERT INTO company_email_domain (id, company_id, domain) VALUES (@domainId, @company, @domain);
            """,
            Cancellation,
            ("user", user), ("email", $"{user:N}@acme.test"), ("company", company), ("provider", provider),
            ("domainId", Ids.NewId()), ("domain", domain));
    }

    [TestCase(CompaniesForUser, "company_membership")]
    [TestCase(ProviderById, "identity_provider")]
    [TestCase(ProvidersForDomain, "identity_provider")]
    public async Task Should_VisitOnlyTheMatchingCompany_When_TheInstanceHoldsOthers(string question, string policedTable)
    {
        var (answers, visits) = await AskAsync(question, policedTable, KeyOf(question));

        Assert.Multiple(() =>
        {
            Assert.That(answers, Is.EqualTo(1), "the one company that matches answers");
            Assert.That(visits, Is.EqualTo(1), $"scans of {policedTable}: one per company visited");
        });
    }

    [TestCase(CompaniesForUser, "company_membership", "00000000-0000-0000-0000-00000000dead")]
    [TestCase(ProviderById, "identity_provider", "00000000-0000-0000-0000-00000000dead")]
    [TestCase(ProvidersForDomain, "identity_provider", "nobody-claims-this.test")]
    public async Task Should_VisitNoCompany_When_NothingMatches(string question, string policedTable, string key)
    {
        var (answers, visits) = await AskAsync(question, policedTable, key);

        Assert.Multiple(() =>
        {
            Assert.That(answers, Is.Zero);
            Assert.That(visits, Is.Zero, "an anonymous caller's guess must not cost a visit to every company");
        });
    }

    [TestCase(CompaniesForUser, "company_membership")]
    [TestCase(ProviderById, "identity_provider")]
    [TestCase(ProvidersForDomain, "identity_provider")]
    public async Task Should_AnswerNothing_When_TheCompanyIsSuspended(string question, string policedTable)
    {
        await using (var superuser = await SqlSession.SuperuserAsync(Connections, Cancellation))
        {
            await superuser.ExecuteAsync("UPDATE company SET status = 'SUSPENDED' WHERE id = @company", Cancellation, ("company", company));
        }

        var (answers, _) = await AskAsync(question, policedTable, KeyOf(question));

        Assert.That(answers, Is.Zero, "a suspended company opens no session");
    }

    [TestCase(CompaniesForUser)]
    [TestCase(ProviderById)]
    [TestCase(ProvidersForDomain)]
    public async Task Should_LeaveTheCallersCompanyAsItWas_When_TheQuestionIsAsked(string question)
    {
        var other = await Seed.CompanyAsync(Cancellation);
        await using var app = await SqlSession.AppInCompanyAsync(Connections, other, Cancellation);

        await app.ExecuteAsync(question, Cancellation, ("key", KeyOf(question)));
        var current = await app.SingleAsync<string>("SELECT current_setting('app.current_company', true)", Cancellation);

        Assert.That(current, Is.EqualTo(other.ToString("D")));
    }

    [Test]
    public async Task Should_DropTheLookups_When_TheRowsAreDeleted()
    {
        await using var app = await SqlSession.AppInCompanyAsync(Connections, company, Cancellation);

        var before = await LookupsAsync(app);
        await app.ExecuteAsync(
            """
            DELETE FROM company_membership WHERE company_id = @company;
            DELETE FROM identity_provider WHERE company_id = @company;
            DELETE FROM company_email_domain WHERE company_id = @company;
            """,
            Cancellation,
            ("company", company));
        var after = await LookupsAsync(app);

        Assert.Multiple(() =>
        {
            Assert.That(before, Is.EqualTo(3), "one lookup row per policed row");
            Assert.That(after, Is.Zero);
        });
    }

    [Test]
    public async Task Should_FollowTheDomain_When_ItIsRenamed()
    {
        var renamed = $"r{Ids.NewId():N}.test";
        await using (var app = await SqlSession.AppInCompanyAsync(Connections, company, Cancellation))
        {
            await app.ExecuteAsync(
                "UPDATE company_email_domain SET domain = @renamed WHERE company_id = @company",
                Cancellation,
                ("renamed", renamed), ("company", company));
        }

        var (oldAnswers, _) = await AskAsync(ProvidersForDomain, "identity_provider", domain);
        var (newAnswers, _) = await AskAsync(ProvidersForDomain, "identity_provider", renamed.ToUpperInvariant());

        Assert.Multiple(() =>
        {
            Assert.That(oldAnswers, Is.Zero);
            Assert.That(newAnswers, Is.EqualTo(1), "found under the new name, in any case");
        });
    }

    private string KeyOf(string question) => question switch
    {
        CompaniesForUser => user.ToString("D"),
        ProviderById => provider.ToString("D"),
        _ => domain,
    };

    /// <summary>The answer with no company set, as sign-in asks, and the scans it made of the policed table.</summary>
    private async Task<(long Answers, long Visits)> AskAsync(string question, string policedTable, string key)
    {
        await using var app = await SqlSession.AppAsync(Connections, Cancellation);
        await app.ExecuteAsync("BEGIN", Cancellation);
        var answers = await app.SingleAsync<long>(question, Cancellation, ("key", key));
        var visits = await app.SingleAsync<long>(
            "SELECT seq_scan + coalesce(idx_scan, 0) FROM pg_stat_xact_user_tables WHERE relname = @table",
            Cancellation,
            ("table", policedTable));
        await app.ExecuteAsync("COMMIT", Cancellation);
        return (answers, visits);
    }

    private Task<long> LookupsAsync(SqlSession session) =>
        session.SingleAsync<long>(
            """
            SELECT (SELECT count(*) FROM company_membership_lookup WHERE company_id = @company)
                 + (SELECT count(*) FROM identity_provider_lookup WHERE company_id = @company)
                 + (SELECT count(*) FROM company_email_domain_lookup WHERE company_id = @company)
            """,
            Cancellation,
            ("company", company));
}
