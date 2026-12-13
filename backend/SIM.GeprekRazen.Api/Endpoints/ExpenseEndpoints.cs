using Microsoft.AspNetCore.Http.HttpResults;
using SIM.GeprekRazen.Api.Filters;
using SIM.GeprekRazen.Application.DTOs;
using SIM.GeprekRazen.Application.Services;
using SIM.GeprekRazen.Domain.Enums;

namespace SIM.GeprekRazen.Api.Endpoints;

public static class ExpenseEndpoints
{
    public static RouteGroupBuilder MapExpenseEndpoints(this RouteGroupBuilder api)
    {
        var expenses = api.MapGroup("/expenses")
            .WithTags("Operations - Expenses")
            .RequireAuthorization("Owner");

        expenses.MapGet("/", async Task<IResult> (
                Guid? branchId,
                DateTimeOffset? from,
                DateTimeOffset? to,
                ExpenseCategory? category,
                HttpContext context,
                IExpenseService service,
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
                    category,
                    cancellationToken));
            })
            .WithName("GetExpenses")
            .WithSummary("List expenses with optional branch, date, and category filters.")
            .Produces<IReadOnlyList<ExpenseResponse>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        expenses.MapGet("/{id:guid}", async Task<Results<Ok<ExpenseResponse>, ForbidHttpResult, NotFound>> (
                Guid id,
                HttpContext context,
                IExpenseService service,
                CancellationToken cancellationToken) =>
            {
                if (!BranchAccess.TryResolve(context.User, null, out var allowedBranchId))
                {
                    return TypedResults.Forbid();
                }
                var expense = await service.GetByIdAsync(id, allowedBranchId, cancellationToken);
                return expense is null ? TypedResults.NotFound() : TypedResults.Ok(expense);
            })
            .WithName("GetExpenseById")
            .WithSummary("Get an operational expense by ID.")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        expenses.MapPost("/", async Task<IResult> (
                CreateExpenseRequest request,
                HttpContext context,
                IExpenseService service,
                CancellationToken cancellationToken) =>
            {
                if (!BranchAccess.TryResolve(context.User, request.BranchId, out _)
                    || !BranchAccess.TryGetUserId(context.User, out var userId))
                {
                    return TypedResults.Forbid();
                }
                var expense = await service.CreateAsync(request, userId, cancellationToken);
                return TypedResults.Created($"/api/v1/expenses/{expense.Id}", expense);
            })
            .AddEndpointFilter<ValidationEndpointFilter<CreateExpenseRequest>>()
            .WithName("CreateExpense")
            .WithSummary("Create an operational expense, linking it to the active shift when available.")
            .Produces<ExpenseResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        expenses.MapPut("/{id:guid}", async Task<IResult> (
                Guid id,
                UpdateExpenseRequest request,
                HttpContext context,
                IExpenseService service,
                CancellationToken cancellationToken) =>
            {
                if (!BranchAccess.TryResolve(context.User, null, out var allowedBranchId))
                {
                    return TypedResults.Forbid();
                }
                var expense = await service.UpdateAsync(
                    id,
                    request,
                    allowedBranchId,
                    cancellationToken);
                return expense is null ? TypedResults.NotFound() : TypedResults.Ok(expense);
            })
            .AddEndpointFilter<ValidationEndpointFilter<UpdateExpenseRequest>>()
            .WithName("UpdateExpense")
            .WithSummary("Update an operational expense.")
            .Produces<ExpenseResponse>(StatusCodes.Status200OK)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        expenses.MapDelete("/{id:guid}", async Task<IResult> (
                Guid id,
                HttpContext context,
                IExpenseService service,
                CancellationToken cancellationToken) =>
            {
                if (!BranchAccess.TryResolve(context.User, null, out var allowedBranchId))
                {
                    return TypedResults.Forbid();
                }
                var deleted = await service.DeleteAsync(id, allowedBranchId, cancellationToken);
                return deleted ? TypedResults.NoContent() : TypedResults.NotFound();
            })
            .WithName("DeleteExpense")
            .WithSummary("Delete an operational expense.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return api;
    }
}
