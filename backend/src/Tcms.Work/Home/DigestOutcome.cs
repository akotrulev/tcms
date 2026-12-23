using Tcms.Http.Contract;

namespace Tcms.Work.Home;

/// <summary>What a write of a project's digest came to.</summary>
internal abstract record DigestOutcome
{
    internal sealed record Written(Digest Digest) : DigestOutcome;

    internal sealed record NotAnAiCredential : DigestOutcome;

    internal sealed record NoProject : DigestOutcome;

    internal sealed record NotAllowed : DigestOutcome;

    internal sealed record Refused(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : DigestOutcome;
}
