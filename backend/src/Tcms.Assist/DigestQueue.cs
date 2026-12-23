using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Tcms.Tenancy.Jobs;

namespace Tcms.Assist;

/// <summary>The daily queue over every company, one scope each; nothing is queued with AI off on the instance.</summary>
internal sealed partial class DigestQueue(
    CompanyJobScope companies, IOptions<AssistOptions> assist, ILogger<DigestQueue> logger) : IDigestQueue
{
    public async Task<int> RunAsync(CancellationToken cancellationToken)
    {
        if (!assist.Value.Enabled)
        {
            LogAiOff();
            return 0;
        }

        var queued = 0;
        var run = await companies.ForEachCompanyAsync(
            async (services, token) =>
                queued += await services.GetRequiredService<DigestCompanyQueue>().RunAsync(token),
            cancellationToken);
        LogPass(run.Companies, run.Failed, queued);
        return queued;
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "AI is off on this instance, so no daily digest is queued")]
    private partial void LogAiOff();

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Daily digest queue: {Companies} companies visited, {Failed} failed, {Queued} jobs queued")]
    private partial void LogPass(int companies, int failed, int queued);
}
