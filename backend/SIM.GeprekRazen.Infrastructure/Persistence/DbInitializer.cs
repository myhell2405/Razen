using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SIM.GeprekRazen.Domain.Entities;
using SIM.GeprekRazen.Domain.Enums;

namespace SIM.GeprekRazen.Infrastructure.Persistence;

public static class DbInitializer
{
    public static async Task InitializeAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        using var scope = services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();

        if (await dbContext.Users.AnyAsync(cancellationToken))
        {
            return;
        }

        var adminPassword = configuration["BootstrapUsers:AdminPassword"];
        var ownerPassword = configuration["BootstrapUsers:OwnerPassword"];
        if (string.IsNullOrWhiteSpace(adminPassword) || string.IsNullOrWhiteSpace(ownerPassword))
        {
            throw new InvalidOperationException(
                "BootstrapUsers:AdminPassword and BootstrapUsers:OwnerPassword must be set before seeding an empty users table.");
        }

        dbContext.Users.AddRange(
            new User
            {
                FullName = "Administrator",
                Username = configuration["BootstrapUsers:AdminUsername"] ?? "admin",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(adminPassword),
                Role = UserRole.Admin
            },
            new User
            {
                FullName = "Owner",
                Username = configuration["BootstrapUsers:OwnerUsername"] ?? "owner",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(ownerPassword),
                Role = UserRole.Owner
            });

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
