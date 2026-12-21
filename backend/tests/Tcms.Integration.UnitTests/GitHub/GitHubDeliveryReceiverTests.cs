using Microsoft.AspNetCore.Http;
using Tcms.Integration.GitHub;

namespace Tcms.Integration.UnitTests.GitHub;

/// <summary>The receiver's parts that need no database: the body cap, the content type and the outcome names. The rest runs in the acceptance tests.</summary>
[TestFixture]
public sealed class GitHubDeliveryReceiverTests
{
    private static DeliveryRequest Request(Stream body, long? length = null, string? contentType = "application/json") =>
        new("pull_request", null, contentType, length, body);

    [TestCase("application/json")]
    [TestCase("application/json; charset=utf-8")]
    [TestCase("Application/JSON")]
    public void Should_TakeTheContentType_When_ItIsJson(string contentType)
    {
        Assert.That(GitHubDeliveryReceiver.IsJson(contentType), Is.True);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("application/x-www-form-urlencoded")]
    [TestCase("text/plain")]
    [TestCase("application/jsonx")]
    [TestCase("application/vnd.api+json")]
    [TestCase("not a media type")]
    public void Should_RefuseTheContentType_When_ItIsNotJson(string? contentType)
    {
        Assert.That(GitHubDeliveryReceiver.IsJson(contentType), Is.False);
    }

    [Test]
    public async Task Should_ReadTheWholeBody_When_ItIsUnderTheCap()
    {
        var bytes = new byte[200_000];
        Random.Shared.NextBytes(bytes);

        var body = await GitHubDeliveryReceiver.ReadBodyAsync(Request(new MemoryStream(bytes)), CancellationToken.None);

        Assert.That(body, Is.EqualTo(bytes));
    }

    [Test]
    public async Task Should_ReadAnEmptyBody_As_NoBytes()
    {
        var body = await GitHubDeliveryReceiver.ReadBodyAsync(Request(new MemoryStream()), CancellationToken.None);

        Assert.That(body, Is.Empty);
    }

    [TestCase(GitHubDeliveryReceiver.MaxBodyBytes, false)]
    [TestCase(GitHubDeliveryReceiver.MaxBodyBytes + 1, true)]
    public async Task Should_RefuseTheBody_JustOverFiveMegabytes(int size, bool refused)
    {
        var body = await GitHubDeliveryReceiver.ReadBodyAsync(Request(new MemoryStream(new byte[size])), CancellationToken.None);

        Assert.That(body is null, Is.EqualTo(refused), $"{size} bytes");
    }

    [Test]
    public async Task Should_RefuseUnread_When_TheDeclaredLengthIsOverTheCap()
    {
        var body = await GitHubDeliveryReceiver.ReadBodyAsync(
            Request(new UnreadableStream(), GitHubDeliveryReceiver.MaxBodyBytes + 1L), CancellationToken.None);

        Assert.That(body, Is.Null);
    }

    [Test]
    public async Task Should_ReadOnAndRefuse_When_NoLengthIsDeclaredAndTheBodyRunsOver()
    {
        var body = await GitHubDeliveryReceiver.ReadBodyAsync(
            Request(new MemoryStream(new byte[GitHubDeliveryReceiver.MaxBodyBytes + 100]), null), CancellationToken.None);

        Assert.That(body, Is.Null);
    }

    [Test]
    public void Should_NameEveryOutcomeOnce()
    {
        var names = Enum.GetValues<DeliveryOutcome>().Select(GitHubDeliveryReceiver.Name).ToList();

        Assert.That(
            names,
            Is.EqualTo(new[] { "unknown", "too_large", "unsupported", "refused", "bad_request", "ping", "queued", "ignored" }));
    }

    [Test]
    public void Should_RefuseToNameAnOutcomeThatDoesNotExist()
    {
        Assert.That(() => GitHubDeliveryReceiver.Name((DeliveryOutcome)99), Throws.TypeOf<System.Diagnostics.UnreachableException>());
    }

    [TestCase("Unknown", StatusCodes.Status404NotFound)]
    [TestCase("TooLarge", StatusCodes.Status413PayloadTooLarge)]
    [TestCase("Unsupported", StatusCodes.Status415UnsupportedMediaType)]
    [TestCase("Refused", StatusCodes.Status401Unauthorized)]
    [TestCase("BadRequest", StatusCodes.Status400BadRequest)]
    [TestCase("Ping", StatusCodes.Status200OK)]
    [TestCase("Queued", StatusCodes.Status202Accepted)]
    [TestCase("Ignored", StatusCodes.Status202Accepted)]
    public void Should_AnswerTheStatusOfTheContract_When_AnOutcomeIsRendered(string outcome, int status)
    {
        Assert.That(((IStatusCodeHttpResult)GitHubHookEndpoints.Render(Enum.Parse<DeliveryOutcome>(outcome))).StatusCode, Is.EqualTo(status));
    }

    [Test]
    public void Should_RefuseToRenderAnOutcomeThatDoesNotExist()
    {
        Assert.That(() => GitHubHookEndpoints.Render((DeliveryOutcome)99), Throws.InvalidOperationException);
    }

    private sealed class UnreadableStream : MemoryStream
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("The body was read although its declared length is over the cap.");
    }
}
