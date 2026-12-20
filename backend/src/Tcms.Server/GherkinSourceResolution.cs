namespace Tcms.Server;

/// <summary>
/// What <c>--slug</c> and <c>--actor</c> resolved to. <paramref name="Message"/> is the sentence the operator reads, empty for
/// <see cref="Ready"/>; <paramref name="ExitCode"/> is the Java <c>exitCodeOf</c>: a missing company is <c>1</c>, an actor who
/// cannot author is <c>2</c>.
/// </summary>
public abstract record GherkinSourceResolution(string Message, int ExitCode)
{
    /// <summary>No account on this instance has that address.</summary>
    public sealed record NoSuchActor(string Message) : GherkinSourceResolution(Message, 2);

    /// <summary>No company has that slug.</summary>
    public sealed record NoSuchCompany(string Message) : GherkinSourceResolution(Message, 1);

    /// <summary>The account exists and is not an ACTIVE member of the company, so it cannot author a version.</summary>
    public sealed record NotAMember(string Message) : GherkinSourceResolution(Message, 2);

    public sealed record Ready(Guid CompanyId, Guid ActorUserId) : GherkinSourceResolution(string.Empty, 0);
}
