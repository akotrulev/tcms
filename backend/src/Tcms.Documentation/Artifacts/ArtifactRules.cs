using Tcms.Documentation.Links;
using Tcms.Documentation.Persistence;

namespace Tcms.Documentation.Artifacts;

/// <summary>Every cross-field rule of the register that the schema cannot express, reported together.</summary>
internal static class ArtifactRules
{
    public static ArtifactCheck Validate(ArtifactBody body, bool hasUpload, ArtifactFacts facts)
    {
        var errors = new FieldErrors();
        var scope = body.Scope is ArtifactScopes.Project or ArtifactScopes.Plan ? body.Scope : null;
        var kind = body.Kind is ArtifactKinds.File or ArtifactKinds.DocPageRef or ArtifactKinds.ExternalUrl or ArtifactKinds.GeneratedReport
            ? body.Kind
            : null;
        if (scope is null)
        {
            errors.Add("scope", "Choose whether this belongs to the project or a plan.");
        }

        if (kind is null)
        {
            errors.Add("kind", "Choose what kind of artifact this is.");
        }

        var (title, category, description) = Words(body.Title, body.Category, body.Description, errors);
        ScopeRules(scope, body.PlanId, facts, errors);
        KindRules(kind, body, hasUpload, facts, errors);
        SupersedesRules(scope, body, facts, errors);
        if (!errors.IsEmpty || scope is null || kind is null)
        {
            return new ArtifactCheck.Invalid(errors.ToDictionary());
        }

        return new ArtifactCheck.Registration(new NewArtifact(
            scope,
            scope == ArtifactScopes.Plan ? body.PlanId : null,
            kind,
            category,
            title,
            description,
            kind == ArtifactKinds.DocPageRef ? body.DocPageId : null,
            kind == ArtifactKinds.ExternalUrl ? body.Url?.Trim() : null,
            kind == ArtifactKinds.GeneratedReport ? facts.ReportArtifactId : null,
            body.WriteOnce ?? false));
    }

    /// <summary>A correction's rules: the registration's, minus every field a correction cannot reach.</summary>
    public static ArtifactCheck ValidateCorrection(ArtifactEditBody body)
    {
        var errors = new FieldErrors();
        var (title, category, description) = Words(body.Title, body.Category, body.Description, errors);
        return errors.IsEmpty
            ? new ArtifactCheck.Correction(title, category, description)
            : new ArtifactCheck.Invalid(errors.ToDictionary());
    }

    /// <summary>The two values the status endpoint takes, or null. <c>SUPERSEDED</c> is null with the typos: nobody chooses it.</summary>
    public static string? ParseCirculation(string? candidate) =>
        candidate?.Trim().ToUpperInvariant() switch
        {
            ArtifactStatuses.Active => ArtifactStatuses.Active,
            ArtifactStatuses.Archived => ArtifactStatuses.Archived,
            _ => null,
        };

    private static (string Title, string Category, string? Description) Words(
        string? title, string? category, string? description, FieldErrors errors)
    {
        var trimmedTitle = title?.Trim() ?? string.Empty;
        var trimmedCategory = category?.Trim() ?? string.Empty;
        var trimmedDescription = description?.Trim();
        if (trimmedTitle.Length == 0)
        {
            errors.Add("title", "Give the artifact a title.");
        }
        else if (trimmedTitle.Length > Artifact.MaxTitle)
        {
            errors.Add("title", $"Keep the title to {Artifact.MaxTitle} characters.");
        }

        if (trimmedCategory.Length == 0)
        {
            errors.Add("category", "Give the artifact a category.");
        }
        else if (trimmedCategory.Length > Artifact.MaxCategory)
        {
            errors.Add("category", $"Keep the category to {Artifact.MaxCategory} characters.");
        }

        if (trimmedDescription?.Length > Artifact.MaxDescription)
        {
            errors.Add("description", $"Keep the description to {Artifact.MaxDescription} characters.");
        }

        return (trimmedTitle, trimmedCategory, string.IsNullOrEmpty(trimmedDescription) ? null : trimmedDescription);
    }

    /// <summary>A plan of another project is refused in the words of one that does not exist, so no id can be probed.</summary>
    private static void ScopeRules(string? scope, Guid? planId, ArtifactFacts facts, FieldErrors errors)
    {
        if (scope == ArtifactScopes.Plan)
        {
            if (planId is null)
            {
                errors.Add("planId", "Choose the plan this artifact belongs to.");
            }
            else if (!facts.PlanExists)
            {
                errors.Add("planId", "That plan is not in this project.");
            }
        }
        else if (scope == ArtifactScopes.Project && planId is not null)
        {
            errors.Add("planId", "A project-scope artifact belongs to every plan, so it takes no plan.");
        }
    }

    /// <summary>Each kind needs its own target and none may carry another's.</summary>
    private static void KindRules(string? kind, ArtifactBody body, bool hasUpload, ArtifactFacts facts, FieldErrors errors)
    {
        if (body.ReportJobId is not null && kind != ArtifactKinds.GeneratedReport)
        {
            errors.Add("reportJobId", "Only a pinned report names a report job.");
        }

        switch (kind)
        {
            case ArtifactKinds.DocPageRef:
                if (body.DocPageId is null)
                {
                    errors.Add("docPageId", "Choose the page this artifact points to.");
                }
                else if (!facts.PageIsLive)
                {
                    errors.Add("docPageId", "That page is not in this project.");
                }

                if (body.Url is not null)
                {
                    errors.Add("url", "A documentation reference points at a page, not a URL.");
                }

                break;
            case ArtifactKinds.ExternalUrl:
                UrlRules(body.Url?.Trim(), errors);
                if (body.DocPageId is not null)
                {
                    errors.Add("docPageId", "An external link points at a URL, not a page.");
                }

                break;
            case ArtifactKinds.File:
                if (!hasUpload)
                {
                    errors.Add("kind", "A file is registered by uploading it — send it to POST /projects/{projectId}/artifacts/files instead.");
                }

                if (body.DocPageId is not null)
                {
                    errors.Add("docPageId", "An uploaded file is not a page reference.");
                }

                if (body.Url is not null)
                {
                    errors.Add("url", "An uploaded file points at its own bytes.");
                }

                break;
            case ArtifactKinds.GeneratedReport:
                if (body.ReportJobId is null)
                {
                    errors.Add("reportJobId", "Choose the report this artifact pins.");
                }
                else if (facts.ReportArtifactId is null)
                {
                    errors.Add("reportJobId", "That report is not one this project has finished generating.");
                }

                if (body.DocPageId is not null)
                {
                    errors.Add("docPageId", "A pinned report is not a page reference.");
                }

                if (body.Url is not null)
                {
                    errors.Add("url", "A pinned report points at its own rendered bytes.");
                }

                break;
        }
    }

    /// <summary>The page renders the link inside an anchor, so anything but http and https is refused: a stored script would run.</summary>
    private static void UrlRules(string? url, FieldErrors errors)
    {
        if (string.IsNullOrEmpty(url))
        {
            errors.Add("url", "Give the link this artifact points to.");
        }
        else if (url.Length > Artifact.MaxUrl)
        {
            errors.Add("url", $"Keep the link to {Artifact.MaxUrl} characters.");
        }
        else if (!LinkUrl.IsHttpUri(url))
        {
            errors.Add("url", "Links must start with http:// or https://.");
        }
    }

    /// <summary>
    /// A replacement sits where what it replaces sits, which is what lets the create's own scope gate cover the second row it writes;
    /// and only an <c>ACTIVE</c> row is replaced, so no link of a chain is overwritten.
    /// </summary>
    private static void SupersedesRules(string? scope, ArtifactBody body, ArtifactFacts facts, FieldErrors errors)
    {
        if (body.Supersedes is null)
        {
            return;
        }

        if (facts.Replaced is not { } replaced)
        {
            errors.Add("supersedes", "That artifact is not in this project.");
            return;
        }

        if (replaced.Scope != scope || replaced.PlanId != (scope == ArtifactScopes.Plan ? body.PlanId : null))
        {
            errors.Add("supersedes", "A replacement has to sit where the artifact it replaces sits — the same scope, and the same plan.");
        }
        else if (replaced.Status == ArtifactStatuses.Superseded)
        {
            errors.Add("supersedes", "That artifact has already been replaced. Replace the artifact that replaced it.");
        }
        else if (replaced.Status == ArtifactStatuses.Archived)
        {
            errors.Add("supersedes", "That artifact is archived, so nothing is using it. Restore it first if it is the one being replaced.");
        }
    }
}
