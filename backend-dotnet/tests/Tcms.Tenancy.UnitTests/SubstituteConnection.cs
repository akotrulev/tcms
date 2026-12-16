using System.Data.Common;
using NSubstitute;
using NSubstitute.Extensions;

namespace Tcms.Tenancy.UnitTests;

/// <summary>An NSubstitute <see cref="DbConnection"/> whose commands, parameters and parameter list are recorded.</summary>
internal sealed class SubstituteConnection : IDisposable
{
    public SubstituteConnection()
    {
        Parameter = Substitute.For<DbParameter>();
        Parameters = Substitute.For<DbParameterCollection>();
        Command = Substitute.For<DbCommand>();
        Command.Protected("CreateDbParameter").Returns(Parameter);
        Command.Protected("get_DbParameterCollection").Returns(Parameters);
        Connection = Substitute.For<DbConnection>();
        Connection.Protected("CreateDbCommand").Returns(Command);
    }

    public DbConnection Connection { get; }

    public DbCommand Command { get; }

    public DbParameter Parameter { get; }

    public DbParameterCollection Parameters { get; }

    public void Dispose()
    {
        Command.Dispose();
        Connection.Dispose();
    }
}
