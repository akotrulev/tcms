using System.Diagnostics;
using Microsoft.AspNetCore.Diagnostics;
using Tcms.Http;
using Tcms.Storage;

namespace Tcms.Server;

/// <summary>
/// The one place an exception becomes a response. A body the framework could not read answers the
/// container's <c>Problem</c> for its status (400, 413, 415); an upload the disk has no room for answers
/// 507; anything else is a 500 whose detail names the trace id it was logged under — never the exception's
/// message.
/// </summary>
public sealed partial class TcmsExceptionHandler(ILogger<TcmsExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        if (exception is BadHttpRequestException unreadable)
        {
            LogUnreadableRequest(logger, unreadable, unreadable.StatusCode);
            await ContainerProblems.For(unreadable.StatusCode).ExecuteAsync(httpContext);
            return true;
        }

        if (exception is DiskNearlyFullException full)
        {
            LogDiskNearlyFull(logger, full.FreeBytes, full.TotalBytes);
            StorageTelemetry.UploadRefusedForDisk();
            await ProblemResults.DiskNearlyFull().ExecuteAsync(httpContext);
            return true;
        }

        var traceId = Activity.Current?.TraceId.ToHexString() ?? httpContext.TraceIdentifier;
        LogUnhandled(logger, exception, traceId);
        await ProblemResults.InternalError(traceId).ExecuteAsync(httpContext);
        return true;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Request refused before its endpoint ran: {StatusCode}")]
    private static partial void LogUnreadableRequest(ILogger logger, Exception exception, int statusCode);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Upload refused, the disk is nearly full: {FreeBytes} of {TotalBytes} bytes free")]
    private static partial void LogDiskNearlyFull(ILogger logger, long freeBytes, long totalBytes);

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled exception, answered 500 under trace id {TraceId}")]
    private static partial void LogUnhandled(ILogger logger, Exception exception, string traceId);
}
