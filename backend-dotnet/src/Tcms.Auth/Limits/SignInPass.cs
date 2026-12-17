namespace Tcms.Auth.Limits;

/// <summary>A sign-in the guard admitted (the Java <c>SignInGuard.Pass</c>).</summary>
internal sealed class SignInPass(Action succeeded)
{
    /// <summary>The password was right: hand back what the bounds counted for it.</summary>
    public void Succeeded() => succeeded();
}
