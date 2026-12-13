using Microsoft.AspNetCore.Http.HttpResults;
using SIM.GeprekRazen.Api.Filters;
using SIM.GeprekRazen.Application.DTOs;
using SIM.GeprekRazen.Application.Services;
using SIM.GeprekRazen.Domain.Enums;

namespace SIM.GeprekRazen.Api.Endpoints;

public static class UserEndpoints
{
    public static RouteGroupBuilder MapUserEndpoints(this RouteGroupBuilder api)
    {
        var users = api.MapGroup("/users")
            .WithTags("Users")
            .RequireAuthorization("Owner");

        users.MapGet("/", async Task<IResult> (
                HttpContext context,
                IUserService service,
                CancellationToken cancellationToken) =>
            {
                var results = await service.GetAllAsync(cancellationToken);
                if (context.User.IsInRole("Owner"))
                {
                    return TypedResults.Ok(results);
                }

                if (!BranchAccess.TryResolve(context.User, null, out var branchId)
                    || !branchId.HasValue)
                {
                    return TypedResults.Forbid();
                }

                return TypedResults.Ok(results.Where(user =>
                    user.Role == UserRole.Employee && user.BranchId == branchId));
            })
            .WithName("GetUsers")
            .WithSummary("List all accounts for owners or employees assigned to the manager's branch.");

        users.MapGet("/{id:guid}", async Task<IResult> (
                Guid id,
                HttpContext context,
                IUserService service,
                CancellationToken cancellationToken) =>
            {
                var user = await service.GetByIdAsync(id, cancellationToken);
                if (!context.User.IsInRole("Owner"))
                {
                    if (!BranchAccess.TryResolve(context.User, null, out var branchId)
                        || !branchId.HasValue
                        || user is null
                        || user.Role != UserRole.Employee
                        || user.BranchId != branchId)
                    {
                        return TypedResults.NotFound();
                    }
                }
                return user is null ? TypedResults.NotFound() : TypedResults.Ok(user);
            })
            .WithName("GetUserById")
            .WithSummary("Get a user account by ID.")
            .ProducesProblem(StatusCodes.Status404NotFound);

        users.MapPost("/", async Task<IResult> (
                CreateUserRequest request,
                HttpContext context,
                IUserService service,
                CancellationToken cancellationToken) =>
            {
                if (!context.User.IsInRole("Owner"))
                {
                    var requestedBranchId = request.BranchIds.Count == 1 ? request.BranchIds[0] : (Guid?)null;
                    if (request.Role != UserRole.Employee
                        || !BranchAccess.TryResolve(context.User, requestedBranchId, out var branchId)
                        || !branchId.HasValue)
                    {
                        return TypedResults.Forbid();
                    }

                    request = request with { BranchIds = new[] { branchId.Value } };
                }

                var user = await service.CreateAsync(request, cancellationToken);
                return TypedResults.Created($"/api/v1/users/{user.Id}", user);
            })
            .AddEndpointFilter<ValidationEndpointFilter<CreateUserRequest>>()
            .WithName("CreateUser")
            .WithSummary("Create a user account with a BCrypt-hashed password.")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict);

        users.MapPut("/{id:guid}", async Task<IResult> (
                Guid id,
                UpdateUserRequest request,
                HttpContext context,
                IUserService service,
                CancellationToken cancellationToken) =>
            {
                if (!context.User.IsInRole("Owner"))
                {
                    var requestedBranchId = request.BranchIds.Count == 1 ? request.BranchIds[0] : (Guid?)null;
                    if (!BranchAccess.TryResolve(context.User, requestedBranchId, out var branchId)
                        || !branchId.HasValue)
                    {
                        return TypedResults.Forbid();
                    }

                    var target = await service.GetByIdAsync(id, cancellationToken);
                    if (target is null
                        || target.Role != UserRole.Employee
                        || !target.BranchIds.Contains(branchId.Value))
                    {
                        return TypedResults.NotFound();
                    }

                    if (request.Role != UserRole.Employee)
                    {
                        return TypedResults.Forbid();
                    }

                    request = request with { BranchIds = new[] { branchId.Value } };
                }
                var user = await service.UpdateAsync(id, request, cancellationToken);
                return user is null ? TypedResults.NotFound() : TypedResults.Ok(user);
            })
            .AddEndpointFilter<ValidationEndpointFilter<UpdateUserRequest>>()
            .WithName("UpdateUser")
            .WithSummary("Update a user account and optionally replace its password.")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        users.MapDelete("/{id:guid}", async Task<IResult> (
                Guid id,
                HttpContext context,
                IUserService service,
                CancellationToken cancellationToken) =>
            {
                if (!context.User.IsInRole("Owner"))
                {
                    if (!BranchAccess.TryResolve(context.User, null, out var branchId)
                        || !branchId.HasValue)
                    {
                        return TypedResults.Forbid();
                    }

                    var target = await service.GetByIdAsync(id, cancellationToken);
                    if (target is null
                        || target.Role != UserRole.Employee
                        || target.BranchId != branchId)
                    {
                        return TypedResults.NotFound();
                    }
                }
                var deleted = await service.DeleteAsync(id, cancellationToken);
                return deleted ? TypedResults.NoContent() : TypedResults.NotFound();
            })
            .WithName("DeleteUser")
            .WithSummary("Delete a user account.")
            .ProducesProblem(StatusCodes.Status404NotFound);

        return api;
    }
}
