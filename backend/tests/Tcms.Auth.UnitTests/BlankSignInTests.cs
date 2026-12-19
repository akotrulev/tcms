using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Tcms.Auth.UnitTests;

/// <summary>
/// A blank field on the password sign-in, whose contract declares no 400. It is refused before the guard, the database or the log is
/// touched, so none of them is given here.
/// </summary>
[TestFixture]
public sealed class BlankSignInTests
{
    [TestCase(null, null)]
    [TestCase("a@b.test", "")]
    [TestCase(" ", "a long password")]
    public async Task Should_AnswerABodiless401_When_AFieldIsBlank(string? email, string? password)
    {
        var answer = await AuthEndpoints.LoginAsync(
            new LoginBody(email, password, RememberMe: null), new DefaultHttpContext(), null!, null!, null!, null!, null!, CancellationToken.None);

        Assert.That(answer, Is.InstanceOf<UnauthorizedHttpResult>());
    }
}
