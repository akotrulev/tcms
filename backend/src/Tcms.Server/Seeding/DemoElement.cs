namespace Tcms.Server.Seeding;

/// <summary>The kind of fixture element a refusal is about: the <c>element</c> attribute of <c>tcms.operator.seed.refusals</c>.</summary>
public static class DemoElement
{
    public const string Project = "project";
    public const string DocPage = "doc_page";
    public const string Artifact = "artifact";
    public const string Channel = "notification_channel";
    public const string Token = "api_token";
    public const string Plan = "plan";
    public const string Run = "run";
    public const string Result = "result";
    public const string Ingestion = "ingestion";
}
