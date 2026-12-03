using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SIM.GeprekRazen.Application.Services;
using SIM.GeprekRazen.Infrastructure.Persistence;
using SIM.GeprekRazen.Infrastructure.Services;

namespace SIM.GeprekRazen.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection is not configured.");

        services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));
        services.AddScoped<IBranchService, BranchService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<IProductService, ProductService>();
        services.AddScoped<IUnitService, UnitService>();
        services.AddScoped<IRawMaterialService, RawMaterialService>();
        services.AddScoped<IRecipeService, RecipeService>();
        services.AddScoped<IInventoryService, InventoryService>();
        services.AddScoped<IDailyShiftService, DailyShiftService>();
        services.AddScoped<IOrderService, OrderService>();
        services.AddScoped<IExpenseService, ExpenseService>();
        services.AddScoped<IReportService, ReportService>();
        return services;
    }
}
