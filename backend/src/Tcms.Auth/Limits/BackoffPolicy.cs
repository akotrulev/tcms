namespace Tcms.Auth.Limits;

/// <summary>The Java <c>AttemptBackoff.Policy</c>.</summary>
/// <param name="Attempts">How many attempts inside <paramref name="Window"/> lock the key; the last is still verified.</param>
/// <param name="Window">How long a count lives, from its first attempt, so guessing cannot keep a window open.</param>
/// <param name="Lockout">The first lock; each further lock doubles it.</param>
/// <param name="MaxLockout">The cap on any lock, and the quiet period after which a key's history is forgiven.</param>
internal sealed record BackoffPolicy(int Attempts, TimeSpan Window, TimeSpan Lockout, TimeSpan MaxLockout);
