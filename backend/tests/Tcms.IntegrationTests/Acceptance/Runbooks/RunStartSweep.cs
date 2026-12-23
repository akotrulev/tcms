using System.Net;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Runbooks;

/// <summary>What one caller was answered by the run operations.</summary>
public sealed record RunStartSweepAnswers(
    HttpStatusCode Start,
    HttpStatusCode List,
    HttpStatusCode Read,
    HttpStatusCode Result,
    HttpStatusCode File,
    HttpStatusCode Removal,
    HttpStatusCode Link)
{
    public static RunStartSweepAnswers Every(HttpStatusCode status) => new(status, status, status, status, status, status, status);
}

/// <summary>A run with one file, as a stranger addresses it.</summary>
public sealed record RunStartTarget(Guid Project, Guid Release, Guid Area, Guid Run, Guid Test, Guid File);

/// <summary>The refusals of a result that lacks what was looked at, in the order TD2's TC-RB-084 names them.</summary>
public sealed record RunStartFieldAnswers(
    HttpStatusCode PassedWithoutSurface,
    HttpStatusCode FailedWithoutSurface,
    HttpStatusCode PassedWithoutSeen,
    HttpStatusCode FailedWithBlankSeen,
    HttpStatusCode NotRunWithoutWhy,
    HttpStatusCode NotRunWithSurface)
{
    public static RunStartFieldAnswers Every(HttpStatusCode status) => new(status, status, status, status, status, status);
}

/// <summary>Drivers over several operations or several bodies, so a test body stays linear.</summary>
public static class RunStartSweep
{
    public static async Task<RunStartSweepAnswers> AnswersAsync(
        RunStartClient client, RunStartTarget target, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(target);
        var start = await client.StartRawAsync(target.Release, RunStartBodies.Start(target.Area, 1), cancellationToken);
        var list = await client.ListRawAsync(target.Release, target.Area, 1, cancellationToken);
        var read = await client.GetRawAsync(target.Release, target.Run, cancellationToken);
        var result = await client.ResultRawAsync(
            target.Release, target.Run, target.Test, RunStartBodies.Passed("Stranger saw it"), cancellationToken);
        var file = await client.FileRawAsync(target.Release, target.Run, target.File, null, cancellationToken);
        var removal = await client.RemoveFileRawAsync(target.Release, target.Run, target.File, cancellationToken);
        var link = await client.ProjectLinkRawAsync(target.Project, cancellationToken);
        return new RunStartSweepAnswers(
            start.StatusCode,
            list.StatusCode,
            read.StatusCode,
            result.StatusCode,
            file.StatusCode,
            removal.StatusCode,
            link.StatusCode);
    }

    public static async Task<RunStartFieldAnswers> FieldAnswersAsync(
        RunStartClient client, Guid releaseId, Guid runId, Guid testId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(client);

        async Task<HttpStatusCode> SendAsync(CaseBody body) =>
            (await client.ResultRawAsync(releaseId, runId, testId, body, cancellationToken)).StatusCode;

        return new RunStartFieldAnswers(
            await SendAsync(RunStartBodies.Result("PASSED", null, "seen")),
            await SendAsync(RunStartBodies.Result("FAILED", null, "seen")),
            await SendAsync(RunStartBodies.Result("PASSED", "SCREEN", null)),
            await SendAsync(RunStartBodies.Result("FAILED", "SCREEN", "   ")),
            await SendAsync(RunStartBodies.Result("NOT_RUN", null, null)),
            await SendAsync(RunStartBodies.Result("NOT_RUN", "SCREEN", "no card")));
    }
}
