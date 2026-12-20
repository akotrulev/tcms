namespace Tcms.Server;

/// <summary>Endpoint metadata marking a contract operation answered by the 501 stub, not by a module.</summary>
public sealed record ContractStub(ContractOperation Operation);
