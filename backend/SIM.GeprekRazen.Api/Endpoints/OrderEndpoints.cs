using Microsoft.AspNetCore.Http.HttpResults;
using SIM.GeprekRazen.Api.Filters;
using SIM.GeprekRazen.Application.DTOs;
using SIM.GeprekRazen.Application.Services;
using SIM.GeprekRazen.Domain.Enums;

namespace SIM.GeprekRazen.Api.Endpoints;

public static class OrderEndpoints
{
    public static RouteGroupBuilder MapOrderEndpoints(this RouteGroupBuilder api)
    {
        var orders = api.MapGroup("/orders")
            .WithTags("Operations - POS Orders")
            .RequireAuthorization("Cashier");

        orders.MapGet("/", async Task<IResult> (
                Guid? branchId,
                Guid? shiftId,
                DateTimeOffset? from,
                DateTimeOffset? to,
                OrderStatus? status,
                HttpContext context,
                IOrderService service,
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
                    shiftId,
                    from,
                    to,
                    status,
                    cancellationToken));
            })
            .WithName("GetOrders")
            .WithSummary("List POS orders with optional branch, shift, date, and status filters.")
            .Produces<IReadOnlyList<OrderResponse>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        orders.MapGet("/{id:guid}", async Task<Results<Ok<OrderResponse>, ForbidHttpResult, NotFound>> (
                Guid id,
                HttpContext context,
                IOrderService service,
                CancellationToken cancellationToken) =>
            {
                if (!BranchAccess.TryResolve(context.User, null, out var allowedBranchId))
                {
                    return TypedResults.Forbid();
                }
                var order = await service.GetByIdAsync(id, allowedBranchId, cancellationToken);
                return order is null ? TypedResults.NotFound() : TypedResults.Ok(order);
            })
            .WithName("GetOrderById")
            .WithSummary("Get an order and its item details.")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        orders.MapPost("/", async Task<IResult> (
                CreateOrderRequest request,
                HttpContext context,
                IOrderService service,
                CancellationToken cancellationToken) =>
            {
                if (!BranchAccess.TryResolve(context.User, request.BranchId, out _)
                    || !BranchAccess.TryGetUserId(context.User, out var userId))
                {
                    return TypedResults.Forbid();
                }
                var order = await service.CreateAsync(request, userId, cancellationToken);
                return TypedResults.Created($"/api/v1/orders/{order.Id}", order);
            })
            .AddEndpointFilter<ValidationEndpointFilter<CreateOrderRequest>>()
            .WithName("CreateOrder")
            .WithSummary("Create a POS order, deduct recipe stock, and record sale movements.")
            .WithDescription("Requires an open shift. Recipe stock may go negative; the response records a stock warning when it does.")
            .Produces<OrderResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        orders.MapPost("/{id:guid}/void", async Task<IResult> (
                Guid id,
                VoidOrderRequest request,
                HttpContext context,
                IOrderService service,
                CancellationToken cancellationToken) =>
            {
                if (!BranchAccess.TryResolve(context.User, null, out var allowedBranchId)
                    || !BranchAccess.TryGetUserId(context.User, out var userId))
                {
                    return TypedResults.Forbid();
                }
                var order = await service.VoidAsync(
                    id,
                    request,
                    userId,
                    allowedBranchId,
                    cancellationToken);
                return order is null ? TypedResults.NotFound() : TypedResults.Ok(order);
            })
            .AddEndpointFilter<ValidationEndpointFilter<VoidOrderRequest>>()
            .WithName("VoidOrder")
            .WithSummary("Void a completed order and restore its recipe stock.")
            .WithDescription("The order is marked voided, stock is restored, and OPNAME_ADJUST reversal movements are recorded.")
            .Produces<OrderResponse>(StatusCodes.Status200OK)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        return api;
    }
}
