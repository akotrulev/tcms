namespace Tcms.Project;

/// <summary>What a ladder's move does to the review record — <see cref="ReviewPolicy.Decide"/>'s answer.</summary>
internal enum ReviewMove
{
    /// <summary>Nothing to write: no open review to close, an opt-out, or a review already open.</summary>
    Nothing,

    Open,

    Approve,

    /// <summary>The submitter took it back: no verdict is recorded.</summary>
    Withdraw,

    /// <summary>Somebody else sent it back: a <c>REJECTED</c> approval row names them.</summary>
    Reject,
}
