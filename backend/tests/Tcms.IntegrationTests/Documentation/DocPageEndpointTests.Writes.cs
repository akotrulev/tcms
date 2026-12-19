using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Documentation;

public static partial class DocPageEndpointTests
{
    /// <summary>A retry must not create a second page: a page is a link target, so a duplicate splits traceability.</summary>
    public sealed class Idempotency : DocPageFixture
    {
        [Test]
        public async Task Should_Answer200WithTheSamePage_When_AKeyIsRepeated()
        {
            var key = $"intent-{Ids.NewId():N}";

            var first = await Api.DocPages(Lead).CreateRawAsync(World.Banking, DocPageBodies.Page("Once"), key, Cancellation);
            var retry = await Api.DocPages(Lead).CreateRawAsync(World.Banking, DocPageBodies.Page("Once"), key, Cancellation);

            Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.Created), first.Content);
            Assert.That(retry.StatusCode, Is.EqualTo(HttpStatusCode.OK), retry.Content);
            var live = await DocRows.LivePageCountAsync(World.Acme, World.Banking, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(ApiClient.Deserialize<DocPage>(retry).Id, Is.EqualTo(ApiClient.Deserialize<DocPage>(first).Id));
                Assert.That(live, Is.EqualTo(1));
            });
        }

        [Test]
        public async Task Should_ServeTheBlocks_When_ACreateIsReplayed()
        {
            var key = $"intent-{Ids.NewId():N}";
            var body = DocPageBodies.WithBlocks("Spec", DocPageBodies.Paragraph(null, "The statement"));
            await Api.DocPages(Lead).CreateRawAsync(World.Banking, body, key, Cancellation);

            var retry = await Api.DocPages(Lead).CreateRawAsync(World.Banking, body, key, Cancellation);

            Assert.That(retry.StatusCode, Is.EqualTo(HttpStatusCode.OK), retry.Content);
            var page = ApiClient.Deserialize<DocPage>(retry);
            Assert.That(page.Blocks.Select(block => block.Text), Is.EqualTo(new[] { "The statement" }));
        }

        [Test]
        public async Task Should_CarryNoLocation_When_ACreateIsReplayed()
        {
            var key = $"intent-{Ids.NewId():N}";
            await Api.DocPages(Lead).CreateRawAsync(World.Banking, DocPageBodies.Page("Located"), key, Cancellation);

            var retry = await Api.DocPages(Lead).CreateRawAsync(World.Banking, DocPageBodies.Page("Located"), key, Cancellation);

            Assert.That(retry.StatusCode, Is.EqualTo(HttpStatusCode.OK), retry.Content);
            Assert.That(ApiClient.Header(retry, "Location"), Is.Null, "nothing was created by that request");
        }

        [Test]
        public async Task Should_BurnNoKey_When_ACreateIsReplayed()
        {
            var key = $"intent-{Ids.NewId():N}";
            var first = await Api.DocPages(Lead).CreateRawAsync(World.Banking, DocPageBodies.Page("First"), key, Cancellation);
            await Api.DocPages(Lead).CreateRawAsync(World.Banking, DocPageBodies.Page("First"), key, Cancellation);

            var second = await Api.DocPages(Lead).CreateAsync(World.Banking, DocPageBodies.Page("Second"), Cancellation);

            Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.Created), first.Content);
            Assert.Multiple(() =>
            {
                Assert.That(ApiClient.Deserialize<DocPage>(first).Key, Is.EqualTo("DOC-1"));
                Assert.That(second.Key, Is.EqualTo("DOC-2"));
            });
        }

        [Test]
        public async Task Should_ServeTheOriginal_When_ARetrysPayloadHasDrifted()
        {
            var key = $"intent-{Ids.NewId():N}";
            await Api.DocPages(Lead).CreateRawAsync(World.Banking, DocPageBodies.Page("Original"), key, Cancellation);

            var retry = await Api.DocPages(Lead).CreateRawAsync(World.Banking, DocPageBodies.Page("   "), key, Cancellation);

            Assert.That(retry.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"the key is checked before validation: {retry.Content}");
            Assert.That(ApiClient.Deserialize<DocPage>(retry).Title, Is.EqualTo("Original"));
        }

        [Test]
        public async Task Should_CreateEveryTime_When_NoKeyIsSent()
        {
            await Api.DocPages(Lead).CreateAsync(World.Banking, DocPageBodies.Page("One"), Cancellation);
            await Api.DocPages(Lead).CreateAsync(World.Banking, DocPageBodies.Page("One"), Cancellation);

            Assert.That(await DocRows.LivePageCountAsync(World.Acme, World.Banking, Cancellation), Is.EqualTo(2));
        }

        [TestCase("   ")]
        [TestCase("")]
        public async Task Should_TreatTheKeyAsAbsent_When_ItIsBlank(string key)
        {
            var first = await Api.DocPages(Lead).CreateRawAsync(World.Banking, DocPageBodies.Page("One"), key, Cancellation);
            var second = await Api.DocPages(Lead).CreateRawAsync(World.Banking, DocPageBodies.Page("Two"), key, Cancellation);

            Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.Created), first.Content);
            Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.Created), $"stored as sent, a blank key is one key every client shares: {second.Content}");
            Assert.That(await DocRows.LivePageCountAsync(World.Acme, World.Banking, Cancellation), Is.EqualTo(2));
        }

        [Test]
        public async Task Should_CreateAPage_When_AnotherCompanyUsedTheSameKey()
        {
            const string key = "intent-shared";

            var acme = await Api.DocPages(Lead).CreateRawAsync(World.Banking, DocPageBodies.Page("Acme's"), key, Cancellation);
            var umbra = await Api.DocPages(Outsider).CreateRawAsync(World.UmbraBanking, DocPageBodies.Page("Umbra's"), key, Cancellation);

            Assert.That(acme.StatusCode, Is.EqualTo(HttpStatusCode.Created), acme.Content);
            Assert.That(umbra.StatusCode, Is.EqualTo(HttpStatusCode.Created), umbra.Content);
            Assert.That(ApiClient.Deserialize<DocPage>(umbra).Id, Is.Not.EqualTo(ApiClient.Deserialize<DocPage>(acme).Id));
        }

        [Test]
        public async Task Should_Answer400AndCreateNothing_When_TheKeyIsOverLong()
        {
            var response = await Api.DocPages(Lead).CreateRawAsync(
                World.Banking, DocPageBodies.Page("Long key"), new string('k', 201), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            var live = await DocRows.LivePageCountAsync(World.Acme, World.Banking, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(ApiClient.ErrorFields(response), Does.Contain("Idempotency-Key"));
                Assert.That(live, Is.Zero);
            });
        }
    }

    /// <summary>Two clients, both numbered <c>DOC-1</c>.</summary>
    public sealed class Isolation : DocPageFixture
    {
        [Test]
        public async Task Should_NumberEachCompanyFromOneAndLeakNothing_When_BothCreate()
        {
            var acme = await Api.DocPages(Lead).CreateAsync(World.Banking, DocPageBodies.Page("Acme's spec"), Cancellation);
            var umbra = await Api.DocPages(Outsider).CreateAsync(World.UmbraBanking, DocPageBodies.Page("Umbra's spec"), Cancellation);

            var crossed = await Api.DocPages(Outsider).GetRawAsync(World.Banking, acme.Id, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(acme.Key, Is.EqualTo("DOC-1"));
                Assert.That(umbra.Key, Is.EqualTo("DOC-1"), "keys are numbered per company");
                Assert.That(crossed.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), crossed.Content);
                Assert.That(ApiClient.Body(crossed), Does.Not.Contain("Acme's spec"));
            });
        }

        [Test]
        public async Task Should_Answer404_When_APageIdBelongsToAnotherCompany()
        {
            var umbraPage = await Api.DocPages(Outsider).CreateAsync(World.UmbraBanking, DocPageBodies.Page("Umbra's spec"), Cancellation);

            var read = await Api.DocPages(Lead).GetRawAsync(World.Banking, umbraPage.Id, Cancellation);
            var edit = await Api.DocPages(Lead).EditRawAsync(World.Banking, umbraPage.Id, DocPageBodies.Page("Mine now"), null, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(read.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), read.Content);
                Assert.That(edit.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), edit.Content);
            });
        }
    }
}
