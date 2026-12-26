using Npgsql;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// A PROJECT role that confers nothing, for as long as a test holds it. <c>role</c> is instance-wide catalogue data, and
/// a name the contract does not know breaks <c>GET /roles</c>: the test that inserts one runs alone and deletes its grants
/// before this is disposed.
/// </summary>
public sealed class EmptyProjectRole : IAsyncDisposable
{
    private readonly string ownerConnectionString;

    private EmptyProjectRole(string ownerConnectionString, Guid id)
    {
        this.ownerConnectionString = ownerConnectionString;
        Id = id;
    }

    public Guid Id { get; }

    public static async Task<EmptyProjectRole> InsertAsync(
        string ownerConnectionString, Guid id, CancellationToken cancellationToken)
    {
        await ExecuteAsync(
            ownerConnectionString,
            "INSERT INTO role (id, scope, name, assignable) VALUES (@id, 'PROJECT', 'Empty ' || @id, false)",
            id,
            cancellationToken);
        return new EmptyProjectRole(ownerConnectionString, id);
    }

    public async ValueTask DisposeAsync() =>
        await ExecuteAsync(ownerConnectionString, "DELETE FROM role WHERE id = @id", Id, CancellationToken.None);

    private static async Task ExecuteAsync(
        string ownerConnectionString, string sql, Guid id, CancellationToken cancellationToken)
    {
        await using var connection = new NpgsqlConnection(ownerConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("id", id);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
