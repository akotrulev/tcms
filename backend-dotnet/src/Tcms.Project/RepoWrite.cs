using RepositoryView = Tcms.Http.Contract.ProjectRepository;

namespace Tcms.Project;

/// <summary>What a repository write came to — the Java <c>GateResult&lt;ProjectRepoService.Outcome&gt;</c>, flattened.</summary>
internal abstract record RepoWrite
{
    private RepoWrite()
    {
    }

    /// <summary>The project is unreachable, or the repository is not this project's.</summary>
    public sealed record NotFound : RepoWrite;

    public sealed record Forbidden : RepoWrite;

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : RepoWrite;

    public sealed record Created(RepositoryView View) : RepoWrite;

    public sealed record Updated(RepositoryView View) : RepoWrite;

    public sealed record Deleted : RepoWrite;
}
