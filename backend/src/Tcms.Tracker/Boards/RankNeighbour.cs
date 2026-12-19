namespace Tcms.Tracker.Boards;

/// <summary>The issue a placement names, and which side of it the moved one goes.</summary>
internal sealed record RankNeighbour(string Key, bool PlaceAfter)
{
    /// <summary>The request field that named it, which a refusal is about.</summary>
    public string Field => PlaceAfter ? "afterKey" : "beforeKey";
}
