using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Identity.Persistence;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Identity;

/// <summary>
/// Configuring a company's external issuers and directories, gated by <c>company:idp</c> — the Java
/// <c>IdentityProviderService</c>.
/// </summary>
/// <remarks>
/// <para><b>Two credentials leave by one door.</b> The client secret and the bind password are sealed by
/// <see cref="ProviderSecrets"/> before anything else touches them, and are in no view, audit document, log line or error.</para>
/// <para><b>Registering and enabling are two acts</b>: a registration is always disabled.</para>
/// <para>Email domains are a sub-resource here: company-level (unique per company and domain), gated on the same permission
/// and edited on the same screen.</para>
/// </remarks>
internal sealed partial class IdentityProviderService(
    TcmsDbContext db,
    ICompanyContext company,
    ITokenContext token,
    IPermissionEvaluator permissions,
    ProviderSecrets secrets,
    IIdGenerator ids,
    TimeProvider time)
{
    /// <summary>Roles spec §A3: configure identity providers. COMPANY scope.</summary>
    public const string ManageIdp = "company:idp";

    private const string AuditRegistered = "identity_provider.registered";
    private const string AuditUpdated = "identity_provider.updated";
    private const string AuditDomains = "company_email_domain.replaced";
    private const string AuditTarget = "identity_provider";
    private const string AuditDomainTarget = "company_email_domain";

    /// <summary>The company's providers, disabled ones included: a list that hid them could not enable one.</summary>
    public async Task<IdentityProviderOutcome> ListAsync(Guid callerId, CancellationToken cancellationToken)
    {
        if (!await MayManageAsync(callerId, cancellationToken))
        {
            return new IdentityProviderOutcome.Forbidden();
        }

        var providers = await db.Set<IdentityProvider>().AsNoTracking().ToListAsync(cancellationToken);
        return new IdentityProviderOutcome.Listed(
            [.. providers.OrderBy(provider => provider.DisplayName, StringComparer.OrdinalIgnoreCase).Select(IdentityProviderViews.Of)]);
    }

    /// <summary>Registers a provider, always disabled.</summary>
    public async Task<IdentityProviderOutcome> RegisterAsync(
        Guid callerId, IdentityProviderBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!await MayManageAsync(callerId, cancellationToken) || company.CompanyId is not { } companyId)
        {
            return new IdentityProviderOutcome.Forbidden();
        }

        var errors = IdentityProviderValidation.Of(body, registering: true);
        if (errors.Count > 0)
        {
            return new IdentityProviderOutcome.Invalid(errors);
        }

        var now = time.GetUtcNow();
        var key = IdentityProviderValidation.Trimmed(body.Key);
        var displayName = IdentityProviderValidation.Trimmed(body.DisplayName);
        var provider = body.IsDirectory
            ? IdentityProvider.RegisterDirectory(ids.NewId(), companyId, key, displayName, DirectoryOf(body), callerId, now)
            : IdentityProvider.RegisterIssuer(
                ids.NewId(),
                companyId,
                key,
                displayName,
                IdentityProviderValidation.Trimmed(body.IssuerUri),
                IdentityProviderValidation.Trimmed(body.ClientId),
                secrets.Seal(body.ClientSecret),
                callerId,
                now);
        db.Set<IdentityProvider>().Add(provider);
        Audit(companyId, callerId, AuditRegistered, AuditTarget, [provider.Id], Changes(provider), now);
        await db.SaveChangesAsync(cancellationToken);
        return new IdentityProviderOutcome.Registered(IdentityProviderViews.Of(provider));
    }

    /// <summary>
    /// Applies a whole edit, key and kind excepted. Unknown before forbidden, as the Java ordered it; another company's
    /// provider is unknown, because RLS never shows it.
    /// </summary>
    public async Task<IdentityProviderOutcome> UpdateAsync(
        Guid callerId, Guid providerId, IdentityProviderBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        var provider = await db.Set<IdentityProvider>().SingleOrDefaultAsync(row => row.Id == providerId, cancellationToken);
        if (provider is null)
        {
            return new IdentityProviderOutcome.NotFound();
        }

        if (!await MayManageAsync(callerId, cancellationToken))
        {
            return new IdentityProviderOutcome.Forbidden();
        }

        var errors = IdentityProviderValidation.Of(body, registering: false);
        if (errors.Count > 0)
        {
            return new IdentityProviderOutcome.Invalid(errors);
        }

        var now = time.GetUtcNow();
        provider.ApplyEdit(EditOf(body, provider.IsDirectory), callerId, now);
        Audit(provider.CompanyId, callerId, AuditUpdated, AuditTarget, [providerId], Changes(provider), now);
        await db.SaveChangesAsync(cancellationToken);
        return new IdentityProviderOutcome.Saved(IdentityProviderViews.Of(provider));
    }

    public async Task<IdentityProviderOutcome> ListDomainsAsync(Guid callerId, CancellationToken cancellationToken)
    {
        if (!await MayManageAsync(callerId, cancellationToken))
        {
            return new IdentityProviderOutcome.Forbidden();
        }

        return new IdentityProviderOutcome.Domains(await db.Set<CompanyEmailDomain>().AsNoTracking()
            .OrderBy(claim => claim.Domain)
            .Select(claim => claim.Domain)
            .ToListAsync(cancellationToken));
    }

    /// <summary>
    /// Replaces the whole claimed set, lower-cased. Rows still wanted are kept rather than re-inserted, so
    /// <c>created_at</c> still says when the claim was first made. Another company may claim the same domain: refusing
    /// would tell this one that somebody else had.
    /// </summary>
    public async Task<IdentityProviderOutcome> ReplaceDomainsAsync(
        Guid callerId, IReadOnlyList<string?>? submitted, CancellationToken cancellationToken)
    {
        if (!await MayManageAsync(callerId, cancellationToken) || company.CompanyId is not { } companyId)
        {
            return new IdentityProviderOutcome.Forbidden();
        }

        var wanted = new List<string>();
        var refused = new List<string>();
        foreach (var raw in submitted ?? [])
        {
            var domain = raw?.Trim().ToLowerInvariant() ?? string.Empty;
            if (!DomainPattern().IsMatch(domain))
            {
                refused.Add($"'{raw}' is not a domain — enter 'acme.test', not an address.");
            }
            else if (!wanted.Contains(domain, StringComparer.Ordinal))
            {
                wanted.Add(domain);
            }
        }

        if (refused.Count > 0)
        {
            return new IdentityProviderOutcome.Invalid(
                new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal) { ["domains"] = refused });
        }

        var now = time.GetUtcNow();
        await ReplaceClaimsAsync(companyId, wanted, now, cancellationToken);
        Audit(companyId, callerId, AuditDomains, AuditDomainTarget, [], new JsonObject { ["domains"] = new JsonArray([.. wanted.Select(domain => JsonValue.Create(domain))]) }.ToJsonString(), now);
        await db.SaveChangesAsync(cancellationToken);
        return new IdentityProviderOutcome.Domains(wanted);
    }

    private async Task ReplaceClaimsAsync(Guid companyId, List<string> wanted, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var existing = await db.Set<CompanyEmailDomain>().ToListAsync(cancellationToken);
        var held = new HashSet<string>(StringComparer.Ordinal);
        foreach (var claim in existing)
        {
            var domain = claim.Domain.ToLowerInvariant();
            if (wanted.Contains(domain, StringComparer.Ordinal))
            {
                held.Add(domain);
            }
            else
            {
                db.Set<CompanyEmailDomain>().Remove(claim);
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        foreach (var domain in wanted.Where(domain => !held.Contains(domain)))
        {
            db.Set<CompanyEmailDomain>().Add(CompanyEmailDomain.Claim(ids.NewId(), companyId, domain, now));
        }
    }

    private async Task<bool> MayManageAsync(Guid callerId, CancellationToken cancellationToken) =>
        company.CompanyId is not null
        && (await permissions.EvaluateCompanyWideAsync(callerId, cancellationToken)).Has(ManageIdp);

    private DirectorySettings DirectoryOf(IdentityProviderBody body) =>
        new(
            IdentityProviderValidation.Trimmed(body.IssuerUri),
            BlankToNull(body.BindDn),
            secrets.Seal(body.BindPassword),
            body.StartTls == true,
            BlankToNull(body.UserSearchBase),
            BlankToNull(body.UserSearchFilter),
            BlankToNull(body.UserIdAttribute),
            BlankToNull(body.EmailAttribute),
            BlankToNull(body.DisplayNameAttribute));

    /// <summary>
    /// <c>ck_identity_provider_shape</c> requires the client id null on a directory and the directory fields null on an
    /// issuer, so the <em>stored</em> kind decides which half is kept: an edit neither requires nor reads a kind.
    /// </summary>
    private ProviderEdit EditOf(IdentityProviderBody body, bool directory)
    {
        var settings = DirectoryOf(body);
        return new ProviderEdit(
            IdentityProviderValidation.Trimmed(body.DisplayName),
            IdentityProviderValidation.Trimmed(body.IssuerUri),
            directory ? null : IdentityProviderValidation.Trimmed(body.ClientId),
            secrets.Seal(body.ClientSecret),
            directory
                ? settings
                : settings with { UserSearchBase = null, UserSearchFilter = null, UserIdAttribute = null },
            body.JitProvisioning == true,
            body.AutoLinkVerifiedEmail == true,
            BlankToNull(body.GroupClaim),
            body.Enabled == true);
    }

    private void Audit(
        Guid companyId, Guid callerId, string action, string targetType, IReadOnlyList<Guid> targets, string changes, DateTimeOffset now) =>
        db.Set<AuditEvent>().Add(AuditEvent.Record(
            ids.NewId(), companyId, null, callerId, token.Token?.TokenId, action, targetType, targets, changes, now));

    /// <summary>The audit document: <strong>no secret, and not even a placeholder for one</strong>.</summary>
    private static string Changes(IdentityProvider provider) =>
        new JsonObject
        {
            ["key"] = provider.Key,
            ["displayName"] = provider.DisplayName,
            ["issuerUri"] = provider.IssuerUri,
            ["clientId"] = provider.ClientId,
            ["bindDn"] = provider.BindDn,
            ["startTls"] = provider.StartTls,
            ["userSearchBase"] = provider.UserSearchBase,
            ["userSearchFilter"] = provider.UserSearchFilter,
            ["userIdAttribute"] = provider.UserIdAttribute,
            ["jitProvisioning"] = provider.JitProvisioning,
            ["autoLinkVerifiedEmail"] = provider.AutoLinkVerifiedEmail,
            ["enabled"] = provider.Enabled,
        }.ToJsonString();

    private static string? BlankToNull(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>At least two dot-separated labels, no whitespace, no <c>@</c>: catches a pasted address and a typo.</summary>
    [GeneratedRegex(@"^[^@\s.]+(\.[^@\s.]+)+$")]
    private static partial Regex DomainPattern();
}
