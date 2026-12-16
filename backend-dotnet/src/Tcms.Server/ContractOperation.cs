namespace Tcms.Server;

/// <summary>
/// One operation of <c>docs/specs/openapi.yaml</c>: an upper-case method and the contract's path, without
/// the <c>/api/v1</c> server prefix. Identified by the pair: most operations declare no <c>operationId</c>.
/// </summary>
public sealed record ContractOperation(string Method, string Path)
{
    public override string ToString() => $"{Method} {Path}";
}
