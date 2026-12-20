using System.Data;
using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NSubstitute.Extensions;
using Tcms.Tenancy.Persistence;

namespace Tcms.Tenancy.UnitTests;

[TestFixture]
public sealed class CompanyConnectionInterceptorTests
{
    private const string SetCompanySql = "SELECT set_config('app.current_company', @company, false)";

    private static readonly Guid Acme = Guid.Parse("0193f000-0000-7000-8000-00000000a001");

    [Test]
    public async Task Should_SetTheGucToTheCompany_When_TheScopeHasOne()
    {
        using var wire = new SubstituteConnection();
        var context = new CompanyContext();
        context.EnterCompany(Acme);

        await new CompanyConnectionInterceptor(context).ConnectionOpenedAsync(wire.Connection, Opened(wire.Connection), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(wire.Command.CommandText, Is.EqualTo(SetCompanySql));
            Assert.That(wire.Parameter.ParameterName, Is.EqualTo("company"));
            Assert.That(wire.Parameter.DbType, Is.EqualTo(DbType.String));
            Assert.That(wire.Parameter.Value, Is.EqualTo("0193f000-0000-7000-8000-00000000a001"));
            wire.Parameters.Received(1).Add(wire.Parameter);
            _ = wire.Command.Received(1).ExecuteNonQueryAsync(CancellationToken.None);
        });
    }

    [Test]
    public async Task Should_SetTheGucToEmpty_When_TheScopeIsTheInstance()
    {
        using var wire = new SubstituteConnection();
        var context = new CompanyContext();
        context.EnterInstance();

        await new CompanyConnectionInterceptor(context).ConnectionOpenedAsync(wire.Connection, Opened(wire.Connection), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(wire.Command.CommandText, Is.EqualTo(SetCompanySql));
            Assert.That(wire.Parameter.Value, Is.EqualTo(string.Empty));
            _ = wire.Command.Received(1).ExecuteNonQueryAsync(CancellationToken.None);
        });
    }

    [Test]
    public void Should_ThrowBeforeAnySql_When_TheScopeHasNoCompany()
    {
        using var wire = new SubstituteConnection();
        var interceptor = new CompanyConnectionInterceptor(new CompanyContext());

        Assert.Multiple(() =>
        {
            Assert.That(
                () => interceptor.ConnectionOpenedAsync(wire.Connection, Opened(wire.Connection), CancellationToken.None),
                Throws.TypeOf<CompanyContextMissingException>());
            wire.Connection.DidNotReceive().Protected("CreateDbCommand");
        });
    }

    [Test]
    public void Should_SetTheGucToTheCompany_When_OpenedSynchronously()
    {
        using var wire = new SubstituteConnection();
        var context = new CompanyContext();
        context.EnterCompany(Acme);

        new CompanyConnectionInterceptor(context).ConnectionOpened(wire.Connection, Opened(wire.Connection));

        Assert.Multiple(() =>
        {
            Assert.That(wire.Parameter.Value, Is.EqualTo("0193f000-0000-7000-8000-00000000a001"));
            wire.Command.Received(1).ExecuteNonQuery();
        });
    }

    [Test]
    public void Should_ThrowBeforeAnySql_When_OpenedSynchronouslyWithNoCompany()
    {
        using var wire = new SubstituteConnection();
        var interceptor = new CompanyConnectionInterceptor(new CompanyContext());

        Assert.That(
            () => interceptor.ConnectionOpened(wire.Connection, Opened(wire.Connection)),
            Throws.TypeOf<CompanyContextMissingException>());
    }

    private static ConnectionEndEventData Opened(DbConnection opened) =>
        new(
            new EventDefinition(Substitute.For<ILoggingOptions>(), new EventId(1), LogLevel.Debug, "probe", _ => (_, _) => { }),
            (_, _) => string.Empty,
            opened,
            context: null,
            Guid.Empty,
            async: true,
            DateTimeOffset.UnixEpoch,
            TimeSpan.Zero);
}
