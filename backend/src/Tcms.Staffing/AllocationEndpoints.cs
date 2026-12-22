using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Identity;
using Tcms.Tenancy;

namespace Tcms.Staffing;

/// <summary>A project's staffing and its allocations — the Java <c>AllocationController</c>.</summary>
public static class AllocationEndpoints
{
    private const string Allocations = "/projects/{projectId:guid}/allocations";
    private const string Allocation = Allocations + "/{allocationId:guid}";
    private const string NotChange = "You do not have permission to change this project's allocations.";

    public static RouteGroupBuilder MapAllocationEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        var module = api.MapGroup(string.Empty).RequireModule(CompanyModule.Staffing);
        module.MapGet("/projects/{projectId:guid}/staffing", StaffingAsync);
        module.MapPost(Allocations, CreateAsync);
        module.MapPatch(Allocation, AmendAsync);
        module.MapDelete(Allocation, DeleteAsync);
        return api;
    }

    internal static async Task<IResult> StaffingAsync(
        Guid projectId,
        HttpContext http,
        AllocationService allocations,
        string? from,
        string? to,
        CancellationToken cancellationToken) =>
        StaffingQuery.TryDate(from, out var first) && StaffingQuery.TryDate(to, out var last)
            ? StaffingResults.Answer(
                await allocations.StaffingOfAsync(http.User.UserId(), projectId, first, last, cancellationToken),
                "You do not have permission to see this project's staffing.")
            : ContainerProblems.For(StatusCodes.Status400BadRequest);

    internal static async Task<IResult> CreateAsync(
        Guid projectId,
        AllocationBody body,
        HttpContext http,
        AllocationService allocations,
        CancellationToken cancellationToken) =>
        StaffingResults.Answer(
            await allocations.CreateAsync(http.User.UserId(), projectId, body, cancellationToken),
            "You do not have permission to allocate people to this project.",
            StatusCodes.Status201Created);

    internal static async Task<IResult> AmendAsync(
        Guid projectId,
        Guid allocationId,
        JsonElement body,
        HttpContext http,
        AllocationService allocations,
        CancellationToken cancellationToken)
    {
        var sent = new PatchBody(body);
        AllocationPatchBody patch;
        try
        {
            patch = sent.As<AllocationPatchBody>();
        }
        catch (MalformedBodyException)
        {
            return StaffingResults.Refused("body", "The request body could not be read as an allocation.");
        }

        return StaffingResults.Answer(
            await allocations.AmendAsync(http.User.UserId(), projectId, allocationId, patch, sent, cancellationToken), NotChange);
    }

    internal static async Task<IResult> DeleteAsync(
        Guid projectId, Guid allocationId, HttpContext http, AllocationService allocations, CancellationToken cancellationToken) =>
        StaffingResults.Answer(
            await allocations.DeleteAsync(http.User.UserId(), projectId, allocationId, cancellationToken), NotChange);
}
