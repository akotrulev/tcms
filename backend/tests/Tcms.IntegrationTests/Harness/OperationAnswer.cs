using System.Net;
using Tcms.Server;

namespace Tcms.IntegrationTests.Harness;

/// <summary>What one contract operation answered: its status and its body (empty when it has none).</summary>
public sealed record OperationAnswer(ContractOperation Operation, HttpStatusCode Status, string Body)
{
    public override string ToString() => $"{Operation} -> {(int)Status}{(Body.Length > 0 ? $" {Body}" : string.Empty)}";
}
