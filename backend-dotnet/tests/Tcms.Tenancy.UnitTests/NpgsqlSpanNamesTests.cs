using Npgsql;
using Tcms.Tenancy.Persistence;

namespace Tcms.Tenancy.UnitTests;

[TestFixture]
public sealed class NpgsqlSpanNamesTests
{
    [TestCase("SELECT * FROM outbox WHERE id = @p0 FOR UPDATE", "SELECT")]
    [TestCase("  \n\tupdate outbox SET status = @p0", "UPDATE")]
    [TestCase("WITH due AS (SELECT 1) SELECT * FROM due", "WITH")]
    [TestCase("select(1)", "SELECT")]
    [TestCase("SELECT set_config('app.current_company', @p0, false)", "SELECT")]
    [TestCase("INSERT INTO outbox (id) VALUES (@p0);", "INSERT")]
    public void Should_NameTheSpanByTheOperation_When_TheCommandStartsWithOne(string sql, string name) =>
        Assert.That(NpgsqlSpanNames.For(sql), Is.EqualTo(name));

    [TestCase("")]
    [TestCase(null)]
    [TestCase("acme_secret_table_name")]
    [TestCase("-- a comment first\nSELECT 1")]
    public void Should_UseTheFallback_When_TheFirstWordIsNoOperation(string? sql) =>
        Assert.That(NpgsqlSpanNames.For(sql), Is.EqualTo(NpgsqlSpanNames.Fallback), "never text from the command as a name");

    [Test]
    public void Should_NameABatchByItsFirstCommand_When_ItHasOne()
    {
        using var batch = new NpgsqlBatch();
        batch.BatchCommands.Add(new NpgsqlBatchCommand("DELETE FROM outbox"));
        batch.BatchCommands.Add(new NpgsqlBatchCommand("INSERT INTO outbox (id) VALUES (1)"));

        Assert.That(NpgsqlSpanNames.ForBatch(batch), Is.EqualTo("DELETE"));
    }

    [Test]
    public void Should_UseTheFallback_When_TheBatchIsEmpty()
    {
        using var batch = new NpgsqlBatch();

        Assert.That(NpgsqlSpanNames.ForBatch(batch), Is.EqualTo(NpgsqlSpanNames.Fallback));
    }

    [Test]
    public void Should_NameACommandByItsText_When_ItHasOne()
    {
        using var command = new NpgsqlCommand("COMMIT");

        Assert.That(NpgsqlSpanNames.ForCommand(command), Is.EqualTo("COMMIT"));
    }
}
