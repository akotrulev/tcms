using SettingsView = Tcms.Http.Contract.ProjectSettings;

namespace Tcms.Project;

/// <summary>What a settings write came to — the Java <c>ProjectSettingsService.Outcome</c>.</summary>
public abstract record SettingsWrite
{
    private SettingsWrite()
    {
    }

    public sealed record NotFound : SettingsWrite;

    public sealed record Forbidden : SettingsWrite;

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : SettingsWrite;

    public sealed record Updated(SettingsView View) : SettingsWrite;
}
