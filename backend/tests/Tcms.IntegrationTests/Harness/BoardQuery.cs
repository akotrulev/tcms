namespace Tcms.IntegrationTests.Harness;

/// <summary>The query of <c>GET /board</c>; a null member is not sent.</summary>
public sealed record BoardQuery
{
    public Guid? ProjectId { get; init; }

    public Guid? TeamId { get; init; }

    public bool? Mine { get; init; }

    /// <summary>Plan 037: <c>blocked=true|false</c>, sent by the board-cards read (<c>BoardClient.CardsRawAsync</c>); <c>GET /board</c> does not declare it.</summary>
    public bool? Blocked { get; init; }
}
