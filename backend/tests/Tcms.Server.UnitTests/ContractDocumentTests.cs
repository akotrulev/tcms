namespace Tcms.Server.UnitTests;

[TestFixture]
public sealed class ContractDocumentTests
{
    private const string Contract = """
        openapi: 3.1.0
        servers:
          - url: /api/v1
        paths:
          /projects/{projectId}:
            parameters:
              - { name: projectId, in: path, required: true, schema: { type: string } }
            get:
              operationId: getProject
              responses: { '200': { description: ok } }
            delete:
              responses: { '204': { description: gone } }
          /tokens/{permission}:
            get:
              parameters:
                - { name: permission, in: path, schema: { type: string, example: token:issue } }
              responses: { '200': { description: ok } }
        """;

    [Test]
    public void Should_ReadEveryMethodOfEveryPath_When_SomeDeclareNoOperationId()
    {
        var operations = ContractDocument.ReadOperations(Contract);

        Assert.That(operations, Is.EqualTo(new ContractOperation[]
        {
            new("GET", "/projects/{projectId}"),
            new("DELETE", "/projects/{projectId}"),
            new("GET", "/tokens/{permission}"),
        }));
    }

    [Test]
    public async Task Should_ReadTheEmbeddedContract_When_Loaded()
    {
        var operations = await ContractDocument.LoadEmbeddedAsync(CancellationToken.None);

        Assert.That(operations, Does.Contain(new ContractOperation("POST", "/auth/login")));
    }
}
