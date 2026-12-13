using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using SIM.GeprekRazen.Api.Configuration;
using SIM.GeprekRazen.Application.DTOs;
using SIM.GeprekRazen.Application.Services;
using SIM.GeprekRazen.Domain.Enums;
using SIM.GeprekRazen.Infrastructure.Persistence;

namespace SIM.GeprekRazen.Api.Services;

public sealed class AuthService(AppDbContext dbContext, IOptions<JwtSettings> settings) : IAuthService
{
    public async Task<LoginResponse?> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var username = request.Username.Trim().ToLowerInvariant();
        var user = await dbContext.Users.AsNoTracking()
            .Include(account => account.Branch)
            .Include(account => account.BranchAssignments).ThenInclude(assignment => assignment.Branch)
            .FirstOrDefaultAsync(account => account.Username == username, cancellationToken);
        if (user is null || !user.IsActive || !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
        {
            return null;
        }

        var jwtSettings = settings.Value;
        var issuedAt = DateTimeOffset.UtcNow;
        var lifetime = user.Role == UserRole.Employee
            ? TimeSpan.FromHours(12)
            : TimeSpan.FromMinutes(jwtSettings.ExpirationMinutes);
        var expiresAt = issuedAt.Add(lifetime);
        var claims = new List<Claim>
        {
            new Claim("UserId", user.Id.ToString()),
            new Claim("Username", user.Username),
            new Claim("FullName", user.FullName),
            new Claim("Role", user.Role.ToString())
        };
        claims.AddRange(user.BranchAssignments.Select(assignment => new Claim("BranchId", assignment.BranchId.ToString())));
        var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.SecretKey));
        var signingCredentials = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            jwtSettings.Issuer,
            jwtSettings.Audience,
            claims,
            issuedAt.UtcDateTime,
            expiresAt.UtcDateTime,
            signingCredentials);

        return new LoginResponse(
            new JwtSecurityTokenHandler().WriteToken(token),
            "Bearer",
            expiresAt,
            new AuthenticatedUserResponse(
                user.Id,
                user.Username,
                user.FullName,
                user.Role.ToString(),
                user.BranchId,
                user.Branch?.Name,
                user.BranchAssignments.OrderBy(assignment => assignment.Branch.Name)
                    .Select(assignment => assignment.BranchId).ToArray(),
                user.BranchAssignments.OrderBy(assignment => assignment.Branch.Name)
                    .Select(assignment => assignment.Branch.Name).ToArray()));
    }
}
