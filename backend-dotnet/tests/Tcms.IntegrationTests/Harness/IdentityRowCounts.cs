namespace Tcms.IntegrationTests.Harness;

/// <summary>The rows of the five tables that make somebody able to sign in, counted over the whole instance.</summary>
public sealed record IdentityRowCounts(long Users, long Memberships, long Invitations, long Identities, long SocialIdentities);
