using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Tcms.Tenancy.Persistence;

/// <summary>
/// Keys EF Core's model cache on the registered modules as well as the context type, so two service
/// providers with different module sets (a test host, the scaffolder) never share a model built for the other.
/// </summary>
internal sealed class TcmsModelCacheKeyFactory : IModelCacheKeyFactory
{
    public object Create(DbContext context, bool designTime) =>
        context is TcmsDbContext tcms
            ? (context.GetType(), tcms.ModelKey, designTime)
            : (context.GetType(), designTime);
}
