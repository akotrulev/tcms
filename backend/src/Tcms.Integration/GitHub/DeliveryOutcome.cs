namespace Tcms.Integration.GitHub;

/// <summary>What the receiver did with one delivery; the endpoint maps each to its status (<c>receiveGithubDelivery</c>).</summary>
internal enum DeliveryOutcome
{
    /// <summary><c>404</c>: no connection has this hook id.</summary>
    Unknown,

    /// <summary><c>413</c>: the body is over <see cref="GitHubDeliveryReceiver.MaxBodyBytes"/>.</summary>
    TooLarge,

    /// <summary><c>415</c>: the content type is not <c>application/json</c>.</summary>
    Unsupported,

    /// <summary><c>401</c>: the signature is missing or wrong.</summary>
    Refused,

    /// <summary><c>400</c>: signed, but not a body the receiver can read.</summary>
    BadRequest,

    /// <summary><c>200</c>: a <c>ping</c>.</summary>
    Ping,

    /// <summary><c>202</c>: a <c>pull_request</c> change, recorded for the tracker.</summary>
    Queued,

    /// <summary><c>202</c>: signed, and nothing to do: another event, another action, or an archived project.</summary>
    Ignored,
}
