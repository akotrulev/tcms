namespace Tcms.Identity;

/// <summary>
/// <c>PUT /teams/{teamId}/members/{userId}</c>'s body, read with a nullable flag: the contract's <c>TeamMemberInput</c> has a
/// non-nullable <c>lead</c>, so <c>{}</c> would bind as <c>false</c> and silently demote a lead.
/// </summary>
internal sealed record TeamMemberBody(bool? Lead);
