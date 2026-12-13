using Microsoft.AspNetCore.Http.HttpResults;
using SIM.GeprekRazen.Api.Filters;
using SIM.GeprekRazen.Application.DTOs;
using SIM.GeprekRazen.Application.Services;

namespace SIM.GeprekRazen.Api.Endpoints;

public static class DailyShiftEndpoints
{
    public static RouteGroupBuilder MapDailyShiftEndpoints(this RouteGroupBuilder api)
    {
        var shifts = api.MapGroup("/shifts")
            .WithTags("Operations - Daily Shifts")
            .RequireAuthorization("Cashier");

        shifts.MapGet("/", async Task<IResult> (
                Guid? branchId,
                DateTimeOffset? from,
                DateTimeOffset? to,
                HttpContext context,
                IDailyShiftService service,
                CancellationToken cancellationToken) =>
            {
                if (!BranchAccess.TryResolve(context.User, branchId, out var scopedBranchId))
                {
                    return TypedResults.Forbid();
                }
                if (from.HasValue && to.HasValue && from.Value > to.Value)
                {
                    return TypedResults.Problem(
                        title: "Invalid date range",
                        detail: "'from' must be earlier than or equal to 'to'.",
                        statusCode: StatusCodes.Status400BadRequest);
                }
                return TypedResults.Ok(await service.GetAllAsync(
                    scopedBranchId,
                    from,
                    to,
                    cancellationToken));
            })
            .WithName("GetDailyShifts")
            .WithSummary("List cashier shifts, optionally filtered by branch and opening date.")
            .Produces<IReadOnlyList<DailyShiftResponse>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        shifts.MapGet("/current", async Task<IResult> (
                Guid? branchId,
                HttpContext context,
                IDailyShiftService service,
                CancellationToken cancellationToken) =>
            {
                if (!BranchAccess.TryResolve(context.User, branchId, out var scopedBranchId))
                {
                    return TypedResults.Forbid();
                }
                if (!scopedBranchId.HasValue)
                {
                    return TypedResults.Problem(
                        title: "Branch required",
                        detail: "Provide branchId to look up the current cashier shift.",
                        statusCode: StatusCodes.Status400BadRequest);
                }
                var shift = await service.GetCurrentAsync(scopedBranchId.Value, cancellationToken);
                return shift is null ? TypedResults.NotFound() : TypedResults.Ok(shift);
            })
            .WithName("GetCurrentDailyShift")
            .WithSummary("Get the active cashier shift for one branch.")
            .Produces<DailyShiftResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        shifts.MapPost("/open", async Task<IResult> (
                OpenDailyShiftRequest request,
                HttpContext context,
                IDailyShiftService service,
                CancellationToken cancellationToken) =>
            {
                if (!BranchAccess.TryResolve(context.User, request.BranchId, out _)
                    || !BranchAccess.TryGetUserId(context.User, out var userId))
                {
                    return TypedResults.Forbid();
                }
                var shift = await service.OpenAsync(request, userId, cancellationToken);
                return TypedResults.Created($"/api/v1/shifts/{shift.Id}", shift);
            })
            .AddEndpointFilter<ValidationEndpointFilter<OpenDailyShiftRequest>>()
            .WithName("OpenDailyShift")
            .WithSummary("Open a branch cashier shift.")
            .WithDescription("A branch may have only one open cashier shift at a time.")
            .Produces<DailyShiftResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        shifts.MapPost("/{id:guid}/close", async Task<IResult> (
                Guid id,
                CloseDailyShiftRequest request,
                HttpContext context,
                IDailyShiftService service,
                CancellationToken cancellationToken) =>
            {
                if (!BranchAccess.TryResolve(context.User, null, out var allowedBranchId)
                    || !BranchAccess.TryGetUserId(context.User, out var userId))
                {
                    return TypedResults.Forbid();
                }
                var shift = await service.CloseAsync(
                    id,
                    request,
                    userId,
                    allowedBranchId,
                    cancellationToken);
                return shift is null ? TypedResults.NotFound() : TypedResults.Ok(shift);
            })
            .AddEndpointFilter<ValidationEndpointFilter<CloseDailyShiftRequest>>()
            .WithName("CloseDailyShift")
            .WithSummary("Close a cashier shift and calculate cash reconciliation.")
            .Produces<DailyShiftResponse>(StatusCodes.Status200OK)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        return api;
    }
}
