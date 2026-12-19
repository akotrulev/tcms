namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The fixture of Java's <c>MigrateGherkinSourceTest</c> (plan 033 Q1): two companies, the operator's account and the three
/// that may not act, and the cases on <c>gherkin_source</c>. Fresh ids and slugs per world, so each test migrates its own.
/// </summary>
public sealed record GherkinMigrationWorld
{
    public required Guid Acme { get; init; }

    public required string AcmeSlug { get; init; }

    public required Guid Umbra { get; init; }

    /// <summary>An ACTIVE member of Acme, granted on the ledger project only.</summary>
    public required Guid Actor { get; init; }

    public required string ActorEmail { get; init; }

    /// <summary>An account with no membership in Acme.</summary>
    public required string StrangerEmail { get; init; }

    /// <summary>A membership raised and never accepted.</summary>
    public required string InviteeEmail { get; init; }

    /// <summary><c>MGSL-1</c>: one scenario of three steps.</summary>
    public required Guid Template { get; init; }

    /// <summary><c>MGSL-2</c>: a Background beside the scenario.</summary>
    public required Guid WithBackground { get; init; }

    /// <summary><c>MGSL-3</c>: a Scenario Outline.</summary>
    public required Guid Outline { get; init; }

    /// <summary><c>MGSL-4</c>: text that is not Gherkin.</summary>
    public required Guid Unparsable { get; init; }

    /// <summary><c>MGSL-5</c>: a blob and a step row, as every case looks after a first run.</summary>
    public required Guid AlreadyMigrated { get; init; }

    /// <summary><c>MGSM-1</c>: in the project the actor holds no grant on.</summary>
    public required Guid Unseen { get; init; }

    /// <summary><c>MGSU-1</c>: the other company's case.</summary>
    public required Guid Foreign { get; init; }
}
