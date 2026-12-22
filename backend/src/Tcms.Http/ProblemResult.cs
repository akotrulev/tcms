using Microsoft.AspNetCore.Http;
using Tcms.Http.Contract;

namespace Tcms.Http;

/// <summary>
/// A refusal on its way out: the contract's <see cref="Contract.Problem"/>, announced as
/// <c>application/problem+json</c> and written with <see cref="TcmsJson.Options"/>.
/// </summary>
/// <remarks>
/// This is the port of the Java <c>ProblemWriter</c> and <c>ProblemEnvelope</c>. There is one envelope
/// here, so the media type is decided once, by this type, and no refusal carries the path it was sent
/// to: the generated <c>Problem</c> has no <c>instance</c> member to carry it. <see cref="ExecuteAsync"/>
/// sets the status, the content type and the body and touches no other header — a 429's
/// <c>Retry-After</c> is the caller's to set first.
/// </remarks>
public sealed class ProblemResult : IResult, IStatusCodeHttpResult
{
    public const string MediaType = "application/problem+json";

    internal ProblemResult(Problem problem)
    {
        Problem = problem;
    }

    public Problem Problem { get; }

    int? IStatusCodeHttpResult.StatusCode => Problem.Status;

    /// <summary>This refusal with its detail opened by what refused, for a request over several things.</summary>
    public ProblemResult About(string subject) => new(Problem with { Detail = $"{subject}: {Problem.Detail}" });

    public Task ExecuteAsync(HttpContext httpContext)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        httpContext.Response.StatusCode = Problem.Status;
        return httpContext.Response.WriteAsJsonAsync(
            Problem, TcmsJson.Options, MediaType, httpContext.RequestAborted);
    }
}
