namespace Tcms.ContractGen;

/// <summary>The generator's input and output, relative to <c>backend-dotnet/</c>.</summary>
public static class ContractPaths
{
    public static readonly string OpenApi = Path.Combine("..", "docs", "specs", "openapi.yaml");

    public static readonly string Models = Path.Combine("src", "Tcms.Http", "Contract", "ContractModels.g.cs");
}
