using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Tcms.Assist;

/// <summary>
/// Which contract operations disappear when AI is off, and the filter that makes them. A new operation of this feature
/// needs no entry unless it lies outside the prefixes below.
/// </summary>
public static class AssistSurface
{
    private const string Assist = "/assist";
    private const string CurrentAssistant = "/me/assistants/current";
    private const string ProjectPrefix = "/projects/{projectId}/";

    /// <summary>
    /// Whether the operation answers <c>404</c> on an instance with AI off: all of them but <c>GET /assist</c>, which is how a
    /// client learns that it is.
    /// </summary>
    /// <param name="method">The upper-case HTTP method.</param>
    /// <param name="path">The contract's path, without the <c>/api/v1</c> prefix.</param>
    public static bool IsSwitchedByAi(string method, string path)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(path);
        if (string.Equals(path, Assist, StringComparison.Ordinal))
        {
            return !string.Equals(method, HttpMethods.Get, StringComparison.Ordinal);
        }

        return path.StartsWith(Assist + "/", StringComparison.Ordinal)
               || string.Equals(path, CurrentAssistant, StringComparison.Ordinal)
               || path.StartsWith(ProjectPrefix + "server-agent", StringComparison.Ordinal)
               || path.StartsWith(ProjectPrefix + "ai-jobs", StringComparison.Ordinal);
    }

    /// <summary>Answers <c>404</c> in place of <paramref name="endpoint"/> when AI is off, if the operation is one that <see cref="IsSwitchedByAi"/> names.</summary>
    public static RouteHandlerBuilder GateWhenAiIsOff(this RouteHandlerBuilder endpoint, string method, string path)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        return IsSwitchedByAi(method, path) ? endpoint.AddEndpointFilter<AssistGate>() : endpoint;
    }

    private sealed class AssistGate : IEndpointFilter
    {
        public ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
        {
            var options = context.HttpContext.RequestServices.GetRequiredService<IOptions<AssistOptions>>().Value;
            return options.Enabled ? next(context) : ValueTask.FromResult<object?>(Results.NotFound());
        }
    }
}
