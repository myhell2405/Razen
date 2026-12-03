using Microsoft.AspNetCore.Http.HttpResults;
using SIM.GeprekRazen.Api.Filters;
using SIM.GeprekRazen.Application.DTOs;
using SIM.GeprekRazen.Application.Services;

namespace SIM.GeprekRazen.Api.Endpoints;

public static class UserEndpoints
{
    public static RouteGroupBuilder MapUserEndpoints(this RouteGroupBuilder api)
    {
        var users = api.MapGroup("/users")
            .WithTags("Users")
            .RequireAuthorization("OwnerAdmin");

        users.MapGet("/", async (
                IUserService service,
                CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetAllAsync(cancellationToken)))
            .WithName("GetUsers")
            .WithSummary("List all user accounts.");

        users.MapGet("/{id:guid}", async Task<Results<Ok<UserResponse>, NotFound>> (
                Guid id,
                IUserService service,
                CancellationToken cancellationToken) =>
            {
                var user = await service.GetByIdAsync(id, cancellationToken);
                return user is null ? TypedResults.NotFound() : TypedResults.Ok(user);
            })
            .WithName("GetUserById")
            .WithSummary("Get a user account by ID.")
            .ProducesProblem(StatusCodes.Status404NotFound);

        users.MapPost("/", async Task<Created<UserResponse>> (
                CreateUserRequest request,
                IUserService service,
                CancellationToken cancellationToken) =>
            {
                var user = await service.CreateAsync(request, cancellationToken);
                return TypedResults.Created($"/api/v1/users/{user.Id}", user);
            })
            .AddEndpointFilter<ValidationEndpointFilter<CreateUserRequest>>()
            .WithName("CreateUser")
            .WithSummary("Create a user account with a BCrypt-hashed password.")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict);

        users.MapPut("/{id:guid}", async Task<Results<Ok<UserResponse>, NotFound>> (
                Guid id,
                UpdateUserRequest request,
                IUserService service,
                CancellationToken cancellationToken) =>
            {
                var user = await service.UpdateAsync(id, request, cancellationToken);
                return user is null ? TypedResults.NotFound() : TypedResults.Ok(user);
            })
            .AddEndpointFilter<ValidationEndpointFilter<UpdateUserRequest>>()
            .WithName("UpdateUser")
            .WithSummary("Update a user account and optionally replace its password.")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        users.MapDelete("/{id:guid}", async Task<Results<NoContent, NotFound>> (
                Guid id,
                IUserService service,
                CancellationToken cancellationToken) =>
            {
                var deleted = await service.DeleteAsync(id, cancellationToken);
                return deleted ? TypedResults.NoContent() : TypedResults.NotFound();
            })
            .WithName("DeleteUser")
            .WithSummary("Delete a user account.")
            .ProducesProblem(StatusCodes.Status404NotFound);

        return api;
    }
}
