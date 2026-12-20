using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Tcms.Server.UnitTests;

/// <summary>
/// ASP.NET Core's request lines carry the URL as sent, and a URL here can be a credential: an invitation token in the
/// path, an OAuth code in the query. The host keeps the framework at <c>Warning</c> (plan 033 G1).
/// </summary>
[TestFixture]
public sealed class RequestLoggingTests
{
    private const string UnreachableDatabase = "--ConnectionStrings:App=Host=127.0.0.1;Port=1;Database=tcms;Username=tcms_app;Password=x";

    [TestCase("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Information, false)]
    [TestCase("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning, true)]
    [TestCase("Microsoft.Hosting.Lifetime", LogLevel.Information, true)]
    [TestCase("Tcms.Auth.Abuse", LogLevel.Information, true)]
    public async Task Should_WriteNoRequestUrl_When_TheHostLogsAtItsDefaults(string category, LogLevel level, bool written)
    {
        await using var app = await TcmsApp.BuildAsync([UnreachableDatabase], CancellationToken.None);

        var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger(category);

        Assert.That(logger.IsEnabled(level), Is.EqualTo(written));
    }
}
