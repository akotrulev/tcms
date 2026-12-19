using Microsoft.Extensions.Options;
using Tcms.Tenancy.Persistence;

namespace Tcms.Tenancy.UnitTests;

[TestFixture]
public sealed class ConnectionStringValidatorTests
{
    private const string Valid = "Host=db;Database=tcms;Username=tcms_app;Password=secret-never-echoed";

    [TestCase("")]
    [TestCase("   ")]
    public void Should_RefuseAMissingAppConnection_When_ItIsBlank(string app)
    {
        var result = ConnectionStringValidator.App.Validate(Options.DefaultName, new TcmsConnectionStrings { App = app, Owner = Valid });

        Assert.Multiple(() =>
        {
            Assert.That(result.Failed, Is.True);
            Assert.That(result.FailureMessage, Does.Contain("ConnectionStrings:App is required"));
        });
    }

    [Test]
    public void Should_RefuseAMissingOwnerConnection_When_TheMigratorNeedsIt()
    {
        var result = ConnectionStringValidator.Owner.Validate(Options.DefaultName, new TcmsConnectionStrings { App = Valid });

        Assert.That(result.FailureMessage, Does.Contain("ConnectionStrings:Owner is required"));
    }

    [Test]
    public void Should_AcceptTheAppConnection_When_OnlyTheOwnerIsMissing()
    {
        var result = ConnectionStringValidator.App.Validate(Options.DefaultName, new TcmsConnectionStrings { App = Valid });

        Assert.That(result.Succeeded, Is.True);
    }

    [Test]
    public void Should_RefuseWithoutEchoingIt_When_TheValueIsNotAConnectionString()
    {
        var result = ConnectionStringValidator.App.Validate(Options.DefaultName, new TcmsConnectionStrings { App = "Hots=db;Pasword=hunter2" });

        Assert.Multiple(() =>
        {
            Assert.That(result.FailureMessage, Does.Contain("ConnectionStrings:App is not an Npgsql connection string."));
            Assert.That(result.FailureMessage, Does.Not.Contain("hunter2"));
        });
    }

    [Test]
    public void Should_NameEveryMissingPartAtOnce_When_TheConnectionIsIncomplete()
    {
        var result = ConnectionStringValidator.App.Validate(Options.DefaultName, new TcmsConnectionStrings { App = "Password=secret" });

        Assert.That(result.Failures, Is.EqualTo(new[]
        {
            "ConnectionStrings:App names no Host.",
            "ConnectionStrings:App names no Database.",
            "ConnectionStrings:App names no Username.",
        }));
    }
}
