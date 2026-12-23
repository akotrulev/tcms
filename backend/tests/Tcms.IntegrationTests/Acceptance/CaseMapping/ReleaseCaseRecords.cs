namespace Tcms.IntegrationTests.Acceptance.CaseMapping;

/// <summary>A live case of the project, made through the API.</summary>
public sealed record ReleaseCaseRef(Guid Id, string Key, string Title);

/// <summary>A test run made through <c>createRun</c>, with its execution id for each case id it holds.</summary>
public sealed record ReleaseCaseRun(Guid Id, string Key, IReadOnlyDictionary<Guid, Guid> Executions);
