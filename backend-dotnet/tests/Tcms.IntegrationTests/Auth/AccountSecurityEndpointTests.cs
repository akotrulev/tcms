using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Auth;

/// <summary>
/// The two self-service acts on the calling account — <c>POST /me/password</c> and <c>POST /me/sign-out-others</c> —
/// and <c>hasPassword</c> on <c>/me</c>. Ported from
/// <c>backend/src/test/java/com/tcms/auth/AccountSecurityEndpointTest.java</c>.
/// </summary>
[TestFixture]
[Category("BothBackends")]
public sealed class AccountSecurityEndpointTests : BothBackendsTest
{
    private const string Password = "correct-horse-battery";
    private const string NewPassword = "battery-horse-correct-2";

    [Test]
    public async Task Should_SayTrueAndNothingMore_When_TheAccountHasAPassword()
    {
        var account = await Seed.ProvisionedAdminAsync("Has Password", Password, Cancellation);
        var token = await Api.Auth.SessionForAsync(account, Cancellation);

        var response = await Api.Me(token).GetRawAsync(Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var me = ApiClient.Deserialize<CurrentUser>(response);
        Assert.Multiple(() =>
        {
            Assert.That(me.HasPassword, Is.True);
            Assert.That(response.Content, Does.Not.Contain("passwordHash"), "no hint");
            Assert.That(response.Content, Does.Not.Contain("passwordSetAt"), "no age");
            Assert.That(response.Content, Does.Not.Contain("passwordStrength"), "no strength");
        });
    }

    [Test]
    public async Task Should_ChangeItAndKeepTheSession_When_TheCurrentPasswordIsRight()
    {
        var account = await Seed.ProvisionedAdminAsync("Changer", Password, Cancellation);
        var token = await Api.Auth.SessionForAsync(account, Cancellation);

        var change = await Api.Me(token).ChangePasswordRawAsync(new PasswordChangeInput(Password, NewPassword), Cancellation);
        var me = await Api.Me(token).GetRawAsync(Cancellation);
        var withNew = await Api.Auth.LoginRawAsync(new LoginRequestDto { Email = account.Email, Password = NewPassword }, Cancellation);
        var withOld = await Api.Auth.LoginRawAsync(new LoginRequestDto { Email = account.Email, Password = Password }, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(change.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), change.Content);
            Assert.That(me.StatusCode, Is.EqualTo(HttpStatusCode.OK), "changing a password bumps nothing: the session that asked keeps working");
            Assert.That(withNew.StatusCode, Is.EqualTo(HttpStatusCode.OK), "the new password");
            Assert.That(withOld.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), "the old password");
        });
    }

    [Test]
    public async Task Should_AnswerBadRequestOnCurrentPassword_When_TheCurrentPasswordIsWrong()
    {
        var account = await Seed.ProvisionedAdminAsync("Wrong Current", Password, Cancellation);
        var token = await Api.Auth.SessionForAsync(account, Cancellation);

        var refused = await Api.Me(token).ChangePasswordRawAsync(new PasswordChangeInput("not-the-current-one", NewPassword), Cancellation);
        var withNew = await Api.Auth.LoginRawAsync(new LoginRequestDto { Email = account.Email, Password = NewPassword }, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest),
            $"the session is fine; a 401 would trip the SPA's recovery path for a typo: {refused.Content}");
        var problem = ApiClient.Deserialize<Problem>(refused);
        Assert.Multiple(() =>
        {
            Assert.That(problem.Errors?["currentPassword"][0], Does.EndWith("."));
            Assert.That(withNew.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), "nothing was changed");
        });
    }

    [Test]
    public async Task Should_AnswerTheSameBadRequest_When_TheCurrentPasswordIsNullOnAPasswordAccount()
    {
        var account = await Seed.ProvisionedAdminAsync("Null Current", Password, Cancellation);
        var token = await Api.Auth.SessionForAsync(account, Cancellation);

        var refused = await Api.Me(token).ChangePasswordRawAsync(new PasswordChangeInput(null, NewPassword), Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(refused.Content, Does.Contain("currentPassword"));
    }

    [TestCase("short", "12", TestName = "Should_AnswerUnprocessable_When_TheNewPasswordIsTooShort")]
    [TestCase("xxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxx", "72",
        TestName = "Should_AnswerUnprocessable_When_TheNewPasswordIsTooLong")]
    public async Task Should_AnswerUnprocessableOnNewPassword_When_ThePolicyRefusesIt(string newPassword, string limit)
    {
        var account = await Seed.ProvisionedAdminAsync("Policy", Password, Cancellation);
        var token = await Api.Auth.SessionForAsync(account, Cancellation);

        var refused = await Api.Me(token).ChangePasswordRawAsync(new PasswordChangeInput(Password, newPassword), Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.UnprocessableEntity), refused.Content);
        var problem = ApiClient.Deserialize<Problem>(refused);
        Assert.That(problem.Errors?["newPassword"][0], Does.Contain(limit), "the invitation-accept rules");
    }

    [Test]
    public async Task Should_CheckTheCurrentPasswordFirst_When_BothAreWrong()
    {
        var account = await Seed.ProvisionedAdminAsync("Order", Password, Cancellation);
        var token = await Api.Auth.SessionForAsync(account, Cancellation);

        var refused = await Api.Me(token).ChangePasswordRawAsync(new PasswordChangeInput("not-the-current-one", "short"), Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(refused.Content, Does.Not.Contain("newPassword"), "a stranger learns nothing about the candidate");
    }

    [Test]
    public async Task Should_SetOne_When_TheAccountHasNoPassword()
    {
        var account = await Seed.ProvisionedAdminAsync("Setter", Password, Cancellation);
        var token = await Api.Auth.SessionForAsync(account, Cancellation);
        await Seed.ClearPasswordAsync(account.UserId, Cancellation);
        var before = await Api.Me(token).GetAsync(HttpStatusCode.OK, Cancellation);

        var set = await Api.Me(token).ChangePasswordRawAsync(new PasswordChangeInput(null, NewPassword), Cancellation);
        var after = await Api.Me(token).GetAsync(HttpStatusCode.OK, Cancellation);
        var signIn = await Api.Auth.LoginRawAsync(new LoginRequestDto { Email = account.Email, Password = NewPassword }, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(before.HasPassword, Is.False, "before");
            Assert.That(set.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), set.Content);
            Assert.That(after.HasPassword, Is.True, "after");
            Assert.That(signIn.StatusCode, Is.EqualTo(HttpStatusCode.OK), signIn.Content);
        });
    }

    [Test]
    public async Task Should_RefuseTheSecondIdenticalCall_When_ThePasswordWasJustChanged()
    {
        var account = await Seed.ProvisionedAdminAsync("Twice", Password, Cancellation);
        var token = await Api.Auth.SessionForAsync(account, Cancellation);

        var first = await Api.Me(token).ChangePasswordRawAsync(new PasswordChangeInput(Password, NewPassword), Cancellation);
        var second = await Api.Me(token).ChangePasswordRawAsync(new PasswordChangeInput(Password, NewPassword), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), first.Content);
            Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest),
                "the currentPassword it names has just stopped being current: why it is a POST and not a PUT");
        });
    }

    [Test]
    public async Task Should_RefuseThePasswordChange_When_NoSessionIsPresented()
    {
        var response = await Api.Me(string.Empty).ChangePasswordRawAsync(new PasswordChangeInput(null, NewPassword), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), response.Content);
    }

    [Test]
    public async Task Should_EndEveryOtherSessionAndHandBackAFreshOne_When_SigningOutOthers()
    {
        var account = await Seed.ProvisionedAdminAsync("Sign Out", Password, Cancellation);
        var phone = await Api.Auth.SessionForAsync(account, Cancellation);
        var laptop = await Api.Auth.SessionForAsync(account, Cancellation);
        var epochBefore = await Identity.PermissionVersionAsync(account.UserId, Cancellation);

        var fresh = await Api.Me(laptop).SignOutOthersAsync(HttpStatusCode.OK, Cancellation);
        var epochAfter = await Identity.PermissionVersionAsync(account.UserId, Cancellation);
        var phoneAfter = await Api.Me(phone).GetRawAsync(Cancellation);
        var laptopAfter = await Api.Me(laptop).GetRawAsync(Cancellation);
        var freshAfter = await Api.Me(fresh.Token).GetRawAsync(Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(fresh.Token, Is.Not.Empty.And.Not.EqualTo(laptop), "a 204 would sign the caller out too, one request later");
            Assert.That(fresh.User.Email, Is.EqualTo(account.Email));
            Assert.That(epochAfter, Is.EqualTo(epochBefore + 1));
            Assert.That(phoneAfter.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), "every other session");
            Assert.That(laptopAfter.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), "including the one that asked");
            Assert.That(freshAfter.StatusCode, Is.EqualTo(HttpStatusCode.OK), "the replacement carries the new epoch");
        });
    }
}
