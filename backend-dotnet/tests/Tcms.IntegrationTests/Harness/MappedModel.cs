using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy.Persistence;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The columns the host's <see cref="TcmsDbContext"/> maps, read from its runtime model — the model is whole
/// only at run time, once every module has registered its configurations (plan 025 D6).
/// </summary>
public static class MappedModel
{
    public static async Task<IReadOnlyList<TableColumn>> ColumnsAsync(TcmsAppFactory host)
    {
        ArgumentNullException.ThrowIfNull(host);
        await using var scope = host.Services.CreateAsyncScope();
        var model = scope.ServiceProvider.GetRequiredService<TcmsDbContext>().Model;
        return model.GetEntityTypes()
            .Where(entity => entity.GetTableName() is not null)
            .SelectMany(entity =>
            {
                var table = StoreObjectIdentifier.Table(entity.GetTableName()!, entity.GetSchema());
                return entity.GetProperties().Select(property => new TableColumn(
                    table.Name,
                    property.GetColumnName(table) ?? property.Name,
                    property.GetColumnType(table),
                    property.IsColumnNullable(table)));
            })
            .ToList();
    }
}
