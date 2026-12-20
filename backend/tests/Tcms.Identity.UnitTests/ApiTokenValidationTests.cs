using Tcms.Identity.Persistence;

namespace Tcms.Identity.UnitTests;

/// <summary>What an API-token request must say before a token is minted: a free name, a role a token may carry, a live expiry.</summary>
[TestFixture]
public sealed class ApiTokenValidationTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid UnknownRole = new("0000b600-0000-0000-0000-0000000000bb");

    [Test]
    public async Task Should_PassTheRequest_When_EveryFieldIsGood()
    {
        Assert.That(await ValidateAsync(new ApiTokenRequest("CI", Role.AutomationServiceId, null, null)), Is.Null);
    }

    [TestCase(null)]
    [TestCase("   ")]
    public async Task Should_AskForAName_When_TheNameIsBlank(string? name)
    {
        var errors = await ValidateAsync(new ApiTokenRequest(name, Role.AutomationServiceId, null, null));

        Assert.That(errors?["name"], Is.EqualTo(new[] { "Give the token a name, so it can be told apart when it has to be revoked." }));
    }

    [Test]
    public async Task Should_RefuseTheLength_When_TheNameIsLongerThan120()
    {
        var errors = await ValidateAsync(new ApiTokenRequest(new string('n', 121), Role.AutomationServiceId, null, null));

        Assert.That(errors?["name"], Is.EqualTo(new[] { "Keep the name to 120 characters or fewer." }));
    }

    [Test]
    public async Task Should_RefuseTheName_When_ALiveTokenHasItAfterTrimming()
    {
        var errors = await ValidateAsync(new ApiTokenRequest("  CI  ", Role.AutomationServiceId, null, null), liveName: "CI");

        Assert.That(errors?["name"], Is.EqualTo(new[] { "This company already has a live token called \"CI\". Revoke it first, or choose another name." }));
    }

    [Test]
    public async Task Should_AskForARole_When_NoneIsNamed()
    {
        var errors = await ValidateAsync(new ApiTokenRequest("CI", null, null, null));

        Assert.That(errors?["roleId"], Is.EqualTo(new[] { "Choose the role this token carries. It is not your own role: a token holds one role and nothing else." }));
    }

    [Test]
    public async Task Should_RefuseTheBaseline_When_TheRoleIsCompanyMember()
    {
        var errors = await ValidateAsync(new ApiTokenRequest("CI", Role.CompanyMemberId, null, null));

        Assert.That(errors?["roleId"], Is.EqualTo(new[] { "That is the membership baseline every member holds, not a role a token can carry." }));
    }

    [Test]
    public async Task Should_FileAFieldError_When_TheRoleIsUnknown()
    {
        var errors = await ValidateAsync(new ApiTokenRequest("CI", UnknownRole, null, null));

        Assert.That(errors?["roleId"], Is.EqualTo(new[] { "No such role." }));
    }

    [Test]
    public async Task Should_RefuseTheRole_When_ItIsSystemScope()
    {
        var errors = await ValidateAsync(new ApiTokenRequest("CI", Role.InstanceAdminId, null, null));

        Assert.That(errors?["roleId"], Is.EqualTo(new[] { "Instance-wide roles are not granted to tokens. They are held by people, through the operator CLI." }));
    }

    [TestCase(0)]
    [TestCase(-1)]
    public async Task Should_RefuseTheExpiry_When_ItIsNotInTheFuture(int seconds)
    {
        var errors = await ValidateAsync(new ApiTokenRequest("CI", Role.AutomationServiceId, null, Now.AddSeconds(seconds)));

        Assert.That(errors?["expiresAt"], Is.EqualTo(new[] { "The expiry is in the past, so the token would be unusable the moment it was issued." }));
    }

    [Test]
    public async Task Should_DemandAnExpiry_When_TheRoleIsAgent()
    {
        var errors = await ValidateAsync(new ApiTokenRequest("Agent", Role.AgentId, null, null));

        Assert.That(errors?.Keys, Is.EqualTo(new[] { "expiresAt" }), "Agent is not assignable and is issuable");
    }

    [Test]
    public async Task Should_IssueAnAgentToken_When_ItCarriesAFutureExpiry()
    {
        Assert.That(await ValidateAsync(new ApiTokenRequest("Agent", Role.AgentId, null, Now.AddDays(30))), Is.Null);
    }

    private static Task<IReadOnlyDictionary<string, IReadOnlyList<string>>?> ValidateAsync(ApiTokenRequest request, string liveName = "") =>
        ApiTokenService.ValidateAsync(
            request,
            120,
            Now,
            name => Task.FromResult(name == liveName),
            roleId => Task.FromResult(ScopeOf(roleId)));

    private static string? ScopeOf(Guid roleId) =>
        roleId == Role.InstanceAdminId ? RoleScope.System
        : roleId == Role.AutomationServiceId || roleId == Role.AgentId ? RoleScope.Project
        : null;
}
