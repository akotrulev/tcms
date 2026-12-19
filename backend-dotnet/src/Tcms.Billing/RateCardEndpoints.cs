using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;

namespace Tcms.Billing;

/// <summary><c>/rate-cards</c> — the Java <c>RateCardController</c>.</summary>
public static class RateCardEndpoints
{
    private const string Cards = "/rate-cards";
    private const string Card = Cards + "/{rateCardId:guid}";
    private const string NotRead = "You do not have permission to see rate cards.";
    private const string NotManage = "You do not have permission to change a rate card.";

    public static RouteGroupBuilder MapRateCardEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet(Cards, ListAsync);
        api.MapPost(Cards, CreateAsync);
        api.MapGet(Card, ReadAsync);
        api.MapPut(Card, UpdateAsync);
        api.MapDelete(Card, DeleteAsync);
        return api;
    }

    internal static async Task<IResult> ListAsync(HttpContext http, RateCardService cards, CancellationToken cancellationToken) =>
        BillingResults.Answer(await cards.ListAsync(http.User.UserId(), cancellationToken), NotRead);

    internal static async Task<IResult> ReadAsync(
        Guid rateCardId, HttpContext http, RateCardService cards, CancellationToken cancellationToken) =>
        BillingResults.Answer(await cards.ReadAsync(http.User.UserId(), rateCardId, cancellationToken), NotRead);

    internal static async Task<IResult> CreateAsync(
        RateCardBody body, HttpContext http, RateCardService cards, CancellationToken cancellationToken) =>
        body.HasReadableScopes()
            ? BillingResults.Answer(
                await cards.CreateAsync(http.User.UserId(), body, cancellationToken), NotManage, StatusCodes.Status201Created)
            : ContainerProblems.For(StatusCodes.Status400BadRequest);

    internal static async Task<IResult> UpdateAsync(
        Guid rateCardId, RateCardBody body, HttpContext http, RateCardService cards, CancellationToken cancellationToken) =>
        body.HasReadableScopes()
            ? BillingResults.Answer(await cards.UpdateAsync(http.User.UserId(), rateCardId, body, cancellationToken), NotManage)
            : ContainerProblems.For(StatusCodes.Status400BadRequest);

    internal static async Task<IResult> DeleteAsync(
        Guid rateCardId, HttpContext http, RateCardService cards, CancellationToken cancellationToken) =>
        BillingResults.Answer(await cards.DeleteAsync(http.User.UserId(), rateCardId, cancellationToken), NotManage);
}
