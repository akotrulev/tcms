using Tcms.Http.Contract;

namespace Tcms.Repository.Features;

/// <summary>
/// <c>POST /projects/{projectId}/feature-imports</c> as it arrives, every member nullable so an absent <c>mode</c> or <c>onExisting</c> can be
/// told from a present one (the contract's are non-nullable enums, which would bind <c>{}</c> as <c>PREVIEW</c> and <c>SKIP</c>). The two enums are
/// read as strings for the same reason, so an unknown value is this API's own 400 rather than a bind failure.
/// </summary>
internal sealed record FeatureImportBody(IReadOnlyList<FeatureFileBody?>? Files, Guid? SuiteId, string? OnExisting, string? Mode);

internal sealed record FeatureFileBody(string? Path, string? Content);

/// <summary>The request once its two enums are known.</summary>
internal sealed record ImportInput(
    IReadOnlyList<FeatureFileBody?> Files, Guid? SuiteId, FeatureImportRequestOnExisting OnExisting, FeatureImportRequestMode Mode)
{
    public bool Apply => Mode == FeatureImportRequestMode.APPLY;

    /// <summary>Both enums, or null when either is absent or not one of its members.</summary>
    public static ImportInput? From(FeatureImportBody? body)
    {
        if (body is null)
        {
            return null;
        }

        var mode = body.Mode switch
        {
            "PREVIEW" => FeatureImportRequestMode.PREVIEW,
            "APPLY" => FeatureImportRequestMode.APPLY,
            _ => (FeatureImportRequestMode?)null,
        };
        var onExisting = body.OnExisting switch
        {
            "SKIP" => FeatureImportRequestOnExisting.SKIP,
            "UPDATE" => FeatureImportRequestOnExisting.UPDATE,
            _ => (FeatureImportRequestOnExisting?)null,
        };
        return mode is { } m && onExisting is { } o ? new ImportInput(body.Files ?? [], body.SuiteId, o, m) : null;
    }
}

/// <summary>What the import did, mapped once by <see cref="FeatureImportEndpoints"/>.</summary>
internal abstract record ImportOutcome
{
    private ImportOutcome()
    {
    }

    /// <summary>Project absent, in another company, or one the caller holds no grant on: one bodiless 404.</summary>
    public sealed record NotFound : ImportOutcome;

    /// <summary>The request shape itself is wrong: <c>errors.files</c> or <c>errors.suiteId</c>.</summary>
    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : ImportOutcome;

    /// <summary>The plan, in either mode. A refused row is in here, not out here.</summary>
    public sealed record Planned(FeatureImportPlan Plan) : ImportOutcome;

    /// <summary>Another writer took a key between the plan and the write: nothing was written (409).</summary>
    public sealed record Raced(bool Condition) : ImportOutcome;
}
