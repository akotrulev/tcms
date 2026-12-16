using System.Reflection;

namespace Tcms.Tenancy.Persistence;

/// <summary>
/// An assembly whose <c>IEntityTypeConfiguration&lt;T&gt;</c>s are part of <see cref="TcmsDbContext"/>'s
/// model. Added with <see cref="TenancyServiceCollectionExtensions.RegisterModule"/>.
/// </summary>
public sealed record TcmsModelModule(Assembly Assembly);
