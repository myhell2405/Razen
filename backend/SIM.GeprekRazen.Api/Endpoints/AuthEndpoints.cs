using Microsoft.AspNetCore.Http.HttpResults;
using SIM.GeprekRazen.Api.Filters;
using SIM.GeprekRazen.Application.DTOs;
using SIM.GeprekRazen.Application.Services;

namespace SIM.GeprekRazen.Api.Endpoints;

public static class AuthEndpoints
{
    public static RouteGroupBuilder MapAuthEndpoints(this RouteGroupBuilder api)
    {
        api.MapPost("/auth/login",
                async Task<Results<Ok<LoginResponse>, UnauthorizedHttpResult>> (
                    LoginRequest request,
                    IAuthService authService,
                    CancellationToken cancellationToken) =>
                {
                    var response = await authService.LoginAsync(request, cancellationToken);
                    return response is null
                        ? TypedResults.Unauthorized()
                        : TypedResults.Ok(response);
                })
            .AllowAnonymous()
            .AddEndpointFilter<ValidationEndpointFilter<LoginRequest>>()
            .WithName("Login")
            .WithSummary("Authenticate a user and issue a JWT.")
            .ProducesValidationProblem();

        return api;
    }
}
