namespace Tcms.IntegrationTests.Acceptance.Media;

/// <summary>
/// Acme with the projects Media (<c>MED</c>) and Operations (<c>OPS</c>), and Umbra, another company whose project is keyed
/// <c>MED</c> too, so its issues share Acme's keys. <c>Member</c> works in both Acme projects; <c>Manager</c> and
/// <c>Colleague</c> (a second Member) in Media only; <c>NoGrant</c> belongs to Acme and no project.
/// </summary>
public sealed record MediaWorld(
    Guid Company,
    Guid Project,
    Guid OtherProject,
    Guid UmbraCompany,
    Guid UmbraProject,
    MediaPerson Manager,
    MediaPerson Member,
    MediaPerson Colleague,
    MediaPerson CompanyAdmin,
    MediaPerson Finance,
    MediaPerson AccountManager,
    MediaPerson InstanceAdmin,
    MediaPerson NoGrant,
    MediaPerson Outsider);
