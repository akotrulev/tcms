using RestSharp;

namespace Tcms.IntegrationTests.Acceptance.Modules;

/// <summary>One operation of the four tags, with the sentence its refusal must say and a well-formed request for it.</summary>
/// <param name="Method">The HTTP method.</param>
/// <param name="Path">The contract's path.</param>
/// <param name="Sentence">The <c>detail</c> of the refusal.</param>
public sealed record ModulesOperation(Method Method, string Path, string Sentence)
{
    /// <summary>The request's path and query, ids still in braces; null sends <see cref="Path"/>.</summary>
    public string? Target { get; init; }

    public string? Json { get; init; }

    public override string ToString() => $"{Method.ToString().ToUpperInvariant()} {Path}";
}
