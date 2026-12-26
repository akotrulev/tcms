using Tcms.Identity;
using Tcms.IntegrationTests.Harness;
using Tcms.Tenancy;

namespace Tcms.IntegrationTests.Identity;

/// <summary>
/// The batch questions answer what the single ones answer: over many projects of one person and many people of one
/// project, through every gate, the override, team grants, an API token and the server agent. Each comparison also pins
/// what the answer is, so the two cannot agree on a wrong one.
/// </summary>
[TestFixture]
public sealed class PermissionBatchTests : InProcessTest
{
    private const string Nothing = "PermissionSet[]";

    private Guid acme;
    private Guid zenith;
    private Guid first;
    private Guid second;
    private Guid foreign;
    private Guid zenithProject;
    private Guid absent;
    private Guid inheritor;
    private Guid teamed;
    private Guid dual;
    private Guid noGrant;
    private Guid invited;
    private Guid gone;
    private Guid operatorAccount;
    private Guid zenithLead;
    private RoleQualifierOverride? qualifiers;

    private PermissionBatchFlow Flow => new(App);

    private RoleQualifierOverride Qualifiers => qualifiers ?? throw new InvalidOperationException("SeedThePersonas has not run.");

    private Guid[] Projects => [first, second, foreign, absent];

    private Guid[] People => [inheritor, teamed, dual, noGrant, invited, gone, operatorAccount, zenithLead, ServerAgentAccount.UserId];

    [OneTimeSetUp]
    public async Task SeedThePersonas()
    {
        qualifiers = new RoleQualifierOverride(Postgres.OwnerConnectionString);
        acme = await Seed.CompanyAsync(Cancellation);
        zenith = await Seed.SuspendedCompanyAsync(Cancellation);
        var globex = await Seed.CompanyAsync(Cancellation);
        first = await Seed.ProjectAsync(acme, "BA1", Cancellation);
        second = await Seed.ProjectAsync(acme, "BA2", Cancellation);
        foreign = await Seed.ProjectAsync(globex, "BA1", Cancellation);
        zenithProject = await Seed.ProjectAsync(zenith, "BA1", Cancellation);
        absent = Ids.NewId();

        inheritor = await ActiveAsync("inheritor");
        await Seed.CompanyGrantAsync(acme, RoleIds.Manager, inheritor, Cancellation);
        await Seed.ProjectGrantAsync(acme, RoleIds.Member, inheritor, first, Cancellation);

        teamed = await ActiveAsync("teamed");
        var members = await Seed.TeamAsync(acme, "Batch members", Cancellation);
        var managers = await Seed.TeamAsync(acme, "Batch managers", Cancellation);
        await Seed.TeamMemberAsync(acme, members, teamed, Cancellation);
        await Seed.TeamMemberAsync(acme, managers, teamed, Cancellation);
        await Seed.TeamProjectGrantAsync(acme, RoleIds.Member, members, second, Cancellation);
        await Seed.ProjectGrantAsync(acme, RoleIds.Member, teamed, first, Cancellation);
        await Seed.TeamProjectGrantAsync(acme, RoleIds.Manager, managers, first, Cancellation);

        dual = await ActiveAsync("dual");
        await Seed.CompanyGrantAsync(acme, RoleIds.CompanyAdmin, dual, Cancellation);
        await Seed.ProjectGrantAsync(acme, RoleIds.Member, dual, first, Cancellation);

        noGrant = await ActiveAsync("nogrant");

        invited = await Seed.LabelledAccountAsync("batch-invited", Cancellation);
        await Seed.MembershipAsync(acme, invited, "Invitee", MembershipState.Invited, Cancellation);
        await Seed.ProjectGrantAsync(acme, RoleIds.Manager, invited, first, Cancellation);

        gone = await ActiveAsync("gone");
        await Seed.DeactivateAsync(gone, Cancellation);
        await Seed.InstanceAdminAsync(gone, Cancellation);
        await Seed.ProjectGrantAsync(acme, RoleIds.Manager, gone, first, Cancellation);

        operatorAccount = await Seed.LabelledAccountAsync("batch-operator", Cancellation);
        await Seed.InstanceAdminAsync(operatorAccount, Cancellation);

        zenithLead = await Seed.LabelledAccountAsync("batch-zenith", Cancellation);
        await Seed.MembershipAsync(zenith, zenithLead, "Zenith Lead", MembershipState.Active, Cancellation);
        await Seed.ProjectGrantAsync(zenith, RoleIds.Manager, zenithLead, zenithProject, Cancellation);
    }

    [TearDown]
    public async Task RestoreTheCatalogue()
    {
        await Qualifiers.RestoreAsync(Cancellation);
    }

    [Test]
    public async Task Should_AnswerAsTheSingleQuestion_When_ManyProjectsOfOnePersonAreAsked(
        [Values] Persona persona)
    {
        var user = Of(persona);

        var batch = await Flow.EachProjectAsync(acme, null, user, Projects, Cancellation);
        var single = await Flow.OneProjectAtATimeAsync(acme, null, user, Projects, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(batch, Is.EquivalentTo(single), "the same sets, project by project");
            Assert.That(batch[foreign], Is.EqualTo(Nothing), "another company's project");
            Assert.That(batch[absent], Is.EqualTo(Nothing), "a project that does not exist");
        });
    }

    [Test]
    public async Task Should_AnswerAsTheSingleQuestion_When_ManyPeopleOfOneProjectAreAsked()
    {
        var batch = await Flow.EachUserAsync(acme, null, People, first, Cancellation);
        var single = await Flow.OneUserAtATimeAsync(acme, null, People, first, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(batch, Is.EquivalentTo(single), "the same sets, person by person");
            Assert.That(batch[inheritor], Does.Contain("project:read").And.Not.Contain("release:cut"),
                "the project's Member replaces the inherited Manager, it does not union with it");
            Assert.That(batch[teamed], Does.Contain("release:cut"), "their own Member and their team's Manager, the stronger");
            Assert.That(batch[dual], Does.Contain("company:members").And.Contain("case:create"), "COMPANY and PROJECT terms");
            Assert.That(batch[noGrant], Does.Not.Contain("project:read"), "membership alone shows no project");
            Assert.That(batch[invited], Is.EqualTo(Nothing), "an invitation is not a membership");
            Assert.That(batch[gone], Is.EqualTo(Nothing), "a deactivated account, Instance Admin included");
            Assert.That(batch[operatorAccount], Does.Contain("company:delete"), "the SYSTEM term needs no membership");
            Assert.That(batch[zenithLead], Is.EqualTo(Nothing), "no grant in this company");
            Assert.That(batch[ServerAgentAccount.UserId], Is.EqualTo(Nothing), "the server agent without its token");
        });
    }

    [Test]
    public async Task Should_LeaveOnlyTheSystemTerm_When_TheCompanyIsSuspended()
    {
        Guid[] people = [zenithLead, operatorAccount];

        var batch = await Flow.EachUserAsync(zenith, null, people, zenithProject, Cancellation);
        var single = await Flow.OneUserAtATimeAsync(zenith, null, people, zenithProject, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(batch, Is.EquivalentTo(single));
            Assert.That(batch[zenithLead], Is.EqualTo(Nothing), "a Manager of a suspended company");
            Assert.That(batch[operatorAccount], Does.Contain("company:delete"), "the operator still acts on it");
        });
    }

    [Test]
    public async Task Should_CapEveryProject_When_TheRequestCarriesATokensRole()
    {
        var token = Token(inheritor, RoleIds.Member, null);

        var batch = await Flow.EachProjectAsync(acme, token, inheritor, Projects, Cancellation);
        var single = await Flow.OneProjectAtATimeAsync(acme, token, inheritor, Projects, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(batch, Is.EquivalentTo(single));
            Assert.That(batch[second], Does.Contain("project:read").And.Not.Contain("release:cut"),
                "the inherited Manager, capped to the token's Member");
        });
    }

    [Test]
    public async Task Should_AnswerOnlyThePinnedProject_When_TheTokenNamesOne()
    {
        var token = Token(inheritor, RoleIds.Manager, second);

        var batch = await Flow.EachProjectAsync(acme, token, inheritor, Projects, Cancellation);
        var single = await Flow.OneProjectAtATimeAsync(acme, token, inheritor, Projects, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(batch, Is.EquivalentTo(single));
            Assert.That(batch[first], Is.EqualTo(Nothing), "inert on every other project");
            Assert.That(batch[second], Does.Contain("release:cut"), "the pinned one");
        });
    }

    [Test]
    public async Task Should_AnswerTheServerAgentByItsToken_When_ProjectsAreAskedTogether()
    {
        var token = Token(ServerAgentAccount.UserId, RoleIds.Member, first);

        var batch = await Flow.EachProjectAsync(acme, token, ServerAgentAccount.UserId, Projects, Cancellation);
        var single = await Flow.OneProjectAtATimeAsync(acme, token, ServerAgentAccount.UserId, Projects, Cancellation);
        var beside = await Flow.EachUserAsync(acme, token, [ServerAgentAccount.UserId, inheritor], first, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(batch, Is.EquivalentTo(single));
            Assert.That(batch[first], Does.Contain("project:read"), "its token's project");
            Assert.That(batch[second], Is.EqualTo(Nothing), "no other");
            Assert.That(beside[ServerAgentAccount.UserId], Is.EqualTo(batch[first]), "among other people");
            Assert.That(beside[inheritor], Does.Contain("project:read"), "the person keeps their own terms");
        });
    }

    [Test]
    [NonParallelizable]
    public async Task Should_KeepEachQualifier_When_ProjectsAreAskedTogether()
    {
        await Qualifiers.SetAsync(RoleIds.Member, "project:contribute", "PLAN_SCOPE", Cancellation);
        var qualifiedInheritor = await ActiveAsync("qualified");
        await Seed.CompanyGrantAsync(acme, RoleIds.Member, qualifiedInheritor, Cancellation);
        await Seed.ProjectGrantAsync(acme, RoleIds.Manager, qualifiedInheritor, first, Cancellation);

        var batch = await Flow.EachProjectAsync(acme, null, qualifiedInheritor, Projects, Cancellation);
        var single = await Flow.OneProjectAtATimeAsync(acme, null, qualifiedInheritor, Projects, Cancellation);
        var merged = await Flow.EachProjectAsync(acme, null, teamed, [first, second], Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(batch, Is.EquivalentTo(single));
            Assert.That(batch[first], Does.Contain("project:contribute(All)"), "the project's Manager grant");
            Assert.That(batch[second], Does.Contain("project:contribute(PlanScope)"), "the inherited Member");
            Assert.That(merged[first], Does.Contain("project:contribute(All)"), "PLAN_SCOPE and ALL merge to ALL");
            Assert.That(merged[second], Does.Contain("project:contribute(PlanScope)"), "the team's Member alone");
        });
    }

    [Test]
    [NonParallelizable]
    public async Task Should_ReplaceTheInheritedRole_When_TheGrantNamingTheProjectConfersNothing()
    {
        await using var role = await EmptyProjectRole.InsertAsync(Postgres.OwnerConnectionString, Ids.NewId(), Cancellation);
        var hushed = await ActiveAsync("hushed");
        await Seed.CompanyGrantAsync(acme, RoleIds.Manager, hushed, Cancellation);
        var grant = await Seed.ProjectGrantAsync(acme, role.Id, hushed, first, Cancellation);
        try
        {
            var batch = await Flow.EachProjectAsync(acme, null, hushed, [first, second], Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(batch[first], Does.Not.Contain("project:read"), "a grant is there, so nothing is inherited");
                Assert.That(batch[second], Does.Contain("project:read"), "inherited where no grant names the project");
            });
        }
        finally
        {
            await Seed.DeleteGrantAsync(acme, grant, Cancellation);
        }
    }

    [Test]
    public async Task Should_GiveTheSameAnswers_When_OneScopeAsksProjectByProject()
    {
        var expected = await Flow.EachProjectAsync(acme, null, inheritor, [first, second], Cancellation);

        var (one, other) = await Flow.InOneScopeAsync(acme, null, async evaluator =>
        {
            var replaced = await evaluator.EvaluateAsync(inheritor, first, Cancellation);
            var inherited = await evaluator.EvaluateAsync(inheritor, second, Cancellation);
            return (replaced.ToString(), inherited.ToString());
        });

        Assert.Multiple(() =>
        {
            Assert.That(one, Is.EqualTo(expected[first]));
            Assert.That(other, Is.EqualTo(expected[second]), "the first answer left no trace in what the scope remembers");
        });
    }

    [Test]
    public async Task Should_KeepTheRememberedAnswer_When_ABatchNamesAProjectAlreadyAsked()
    {
        var (alone, together) = await Flow.InOneScopeAsync(acme, null, async evaluator =>
        {
            var asked = await evaluator.EvaluateAsync(inheritor, first, Cancellation);
            var batch = await evaluator.EvaluateEachProjectAsync(inheritor, [first, second, first], Cancellation);
            return (asked, batch);
        });

        Assert.Multiple(() =>
        {
            Assert.That(together[first], Is.SameAs(alone), "one scope, one resolution");
            Assert.That(together.Keys, Is.EquivalentTo(new[] { first, second }), "a repeated id is one answer");
        });
    }

    [Test]
    public async Task Should_AnswerNothingAtAll_When_NoProjectIsNamed()
    {
        var answers = await Flow.EachProjectAsync(acme, null, inheritor, [], Cancellation);

        Assert.That(answers, Is.Empty);
    }

    [Test]
    public void Should_Refuse_When_ABatchNamesAnEmptyProjectId()
    {
        Assert.ThrowsAsync<ArgumentException>(() => Flow.EachProjectAsync(acme, null, inheritor, [first, Guid.Empty], Cancellation));
    }

    [Test]
    public async Task Should_SeeARevokedInheritedRole_When_TheScopeForgets()
    {
        var revocable = await ActiveAsync("revocable");
        var grant = await Seed.CompanyGrantAsync(acme, RoleIds.Manager, revocable, Cancellation);

        var (before, after) = await Flow.InOneScopeAsync(acme, null, async evaluator =>
        {
            var held = await evaluator.EvaluateEachProjectAsync(revocable, [first], Cancellation);
            await Seed.DeleteGrantAsync(acme, grant, Cancellation);
            evaluator.ForgetMemoizedAnswers();
            var asked = await evaluator.EvaluateEachProjectAsync(revocable, [second], Cancellation);
            return (held[first].ToString(), asked[second].ToString());
        });

        Assert.Multiple(() =>
        {
            Assert.That(before, Does.Contain("project:read"));
            Assert.That(after, Does.Not.Contain("project:read"), "the inherited role was remembered, and is forgotten");
        });
    }

    [Test]
    public async Task Should_SeeADeactivatedAccount_When_TheScopeForgets()
    {
        var leaver = await ActiveAsync("leaver");
        await Seed.CompanyGrantAsync(acme, RoleIds.Manager, leaver, Cancellation);

        var (before, after) = await Flow.InOneScopeAsync(acme, null, async evaluator =>
        {
            var held = await evaluator.EvaluateAsync(leaver, first, Cancellation);
            await Seed.DeactivateAsync(leaver, Cancellation);
            evaluator.ForgetMemoizedAnswers();
            return (held.ToString(), (await evaluator.EvaluateAsync(leaver, second, Cancellation)).ToString());
        });

        Assert.Multiple(() =>
        {
            Assert.That(before, Does.Contain("project:read"));
            Assert.That(after, Is.EqualTo(Nothing));
        });
    }

    [Test]
    [NonParallelizable]
    public async Task Should_SeeTheTokensNewCeiling_When_TheScopeForgets()
    {
        var token = Token(inheritor, RoleIds.Manager, null);

        var (before, after) = await Flow.InOneScopeAsync(acme, token, async evaluator =>
        {
            var held = await evaluator.EvaluateAsync(inheritor, second, Cancellation);
            await Qualifiers.SetAsync(RoleIds.Manager, "project:contribute", "PLAN_SCOPE", Cancellation);
            evaluator.ForgetMemoizedAnswers();
            return (held.ToString(), (await evaluator.EvaluateAsync(inheritor, second, Cancellation)).ToString());
        });

        Assert.Multiple(() =>
        {
            Assert.That(before, Does.Contain("project:contribute(All)"));
            Assert.That(after, Does.Contain("project:contribute(PlanScope)"));
        });
    }

    [TestCase("project:read")]
    [TestCase("release:cut")]
    public async Task Should_NameTheSameProjects_When_AccessIsAskedForManyOrOne(string permission)
    {
        var (batch, single) = await Flow.ProjectsWhereAsync(acme, inheritor, Projects, permission, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(batch, Is.EquivalentTo(single));
            Assert.That(batch, Does.Contain(second));
        });
    }

    [TestCase("project:read")]
    [TestCase("release:cut")]
    public async Task Should_NameTheSamePeople_When_AccessIsAskedForManyOrOne(string permission)
    {
        var (batch, single) = await Flow.UsersWhoAsync(acme, People, first, permission, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(batch, Is.EquivalentTo(single));
            Assert.That(batch, Does.Contain(teamed));
        });
    }

    public enum Persona
    {
        Inheritor,
        Teamed,
        Dual,
        NoGrant,
        Invited,
        Deactivated,
        Operator,
        Stranger,
    }

    private Guid Of(Persona persona) => persona switch
    {
        Persona.Inheritor => inheritor,
        Persona.Teamed => teamed,
        Persona.Dual => dual,
        Persona.NoGrant => noGrant,
        Persona.Invited => invited,
        Persona.Deactivated => gone,
        Persona.Operator => operatorAccount,
        Persona.Stranger => zenithLead,
        _ => throw new ArgumentOutOfRangeException(nameof(persona)),
    };

    private ApiTokenPrincipal Token(Guid ownerId, Guid roleId, Guid? projectId) =>
        new(Ids.NewId(), acme, ownerId, roleId, projectId, "batch-test");

    private async Task<Guid> ActiveAsync(string label)
    {
        var userId = await Seed.LabelledAccountAsync($"batch-{label}", Cancellation);
        await Seed.MembershipAsync(acme, userId, label, MembershipState.Active, Cancellation);
        return userId;
    }
}
