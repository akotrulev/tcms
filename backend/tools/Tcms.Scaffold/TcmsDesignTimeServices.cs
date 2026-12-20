using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.DependencyInjection;

namespace Tcms.Scaffold;

/// <summary>Found by <c>dotnet ef</c> in the startup project: replaces the pluralizer with <see cref="TcmsPluralizer"/>.</summary>
internal sealed class TcmsDesignTimeServices : IDesignTimeServices
{
    public void ConfigureDesignTimeServices(IServiceCollection serviceCollection) =>
        serviceCollection.AddSingleton<IPluralizer, TcmsPluralizer>();
}
