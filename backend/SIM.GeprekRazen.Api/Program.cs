using System.Text;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using SIM.GeprekRazen.Api.Configuration;
using SIM.GeprekRazen.Api.Endpoints;
using SIM.GeprekRazen.Api.Middleware;
using SIM.GeprekRazen.Api.Services;
using SIM.GeprekRazen.Application;
using SIM.GeprekRazen.Application.Services;
using SIM.GeprekRazen.Domain.Enums;
using SIM.GeprekRazen.Infrastructure;
using SIM.GeprekRazen.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<FormOptions>(options =>
    options.MultipartBodyLengthLimit = 6 * 1024 * 1024);
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
});

var jwtSettings = builder.Configuration.GetSection("JwtSettings").Get<JwtSettings>()
    ?? throw new InvalidOperationException("JwtSettings configuration is required.");
if (Encoding.UTF8.GetByteCount(jwtSettings.SecretKey) < 32)
{
    throw new InvalidOperationException("JwtSettings:SecretKey must be at least 32 bytes long.");
}

builder.Services.Configure<JwtSettings>(builder.Configuration.GetSection("JwtSettings"));
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddScoped<IAuthService, AuthService>();
var frontendOrigins = builder.Configuration.GetSection("AllowedOrigins").Get<string[]>()
    ?? ["http://localhost:3000"];
builder.Services.AddCors(options => options.AddPolicy("Frontend", policy =>
    policy.WithOrigins(frontendOrigins)
        .AllowAnyHeader()
        .AllowAnyMethod()));
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    foreach (var documentationFile in new[]
    {
        "SIM.GeprekRazen.Api.xml",
        "SIM.GeprekRazen.Application.xml"
    })
    {
        var documentationPath = Path.Combine(AppContext.BaseDirectory, documentationFile);
        if (File.Exists(documentationPath))
        {
            options.IncludeXmlComments(documentationPath, includeControllerXmlComments: true);
        }
    }

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Enter a JWT access token."
    });
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtSettings.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtSettings.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.SecretKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            RoleClaimType = "Role",
            NameClaimType = "Username"
        };
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var principal = context.Principal;
                var userIdValue = principal?.FindFirst("UserId")?.Value;
                var role = principal?.FindFirst("Role")?.Value;
                var tokenBranchIds = principal?.FindAll("BranchId")
                    .Select(claim => claim.Value)
                    .Where(value => Guid.TryParse(value, out _))
                    .OrderBy(value => value, StringComparer.Ordinal)
                    .ToArray() ?? Array.Empty<string>();
                if (!Guid.TryParse(userIdValue, out var userId) || string.IsNullOrEmpty(role))
                {
                    context.Fail("The access token is missing current user details.");
                    return;
                }

                var dbContext = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
                var user = await dbContext.Users.AsNoTracking()
                    .Where(account => account.Id == userId)
                    .Select(account => new { account.IsActive, account.Role })
                    .SingleOrDefaultAsync(context.HttpContext.RequestAborted);
                var currentBranchGuids = user is null
                    ? Array.Empty<Guid>()
                    : await dbContext.UserBranches.AsNoTracking()
                        .Where(assignment => assignment.UserId == userId)
                        .Select(assignment => assignment.BranchId)
                        .ToArrayAsync(context.HttpContext.RequestAborted);
                var normalizedCurrentBranchIds = currentBranchGuids
                    .Select(branchId => branchId.ToString())
                    .OrderBy(value => value, StringComparer.Ordinal)
                    .ToArray();
                if (user is null
                    || !user.IsActive
                    || user.Role.ToString() != role
                    || !tokenBranchIds.SequenceEqual(normalizedCurrentBranchIds, StringComparer.Ordinal))
                {
                    context.Fail("The access token no longer matches the current user assignment.");
                }
            }
        };
    });
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("Owner", policy => policy.RequireRole(nameof(UserRole.Owner)));
    options.AddPolicy("Manager", policy => policy.RequireRole(nameof(UserRole.Admin)));
    options.AddPolicy("Cashier", policy => policy.RequireRole(nameof(UserRole.Employee)));
    options.AddPolicy("ManagerOwner", policy =>
        policy.RequireRole(nameof(UserRole.Owner), nameof(UserRole.Admin)));
});

var app = builder.Build();
app.UseForwardedHeaders();

await using (var migrationScope = app.Services.CreateAsyncScope())
{
    var dbContext = migrationScope.ServiceProvider.GetRequiredService<AppDbContext>();
    await dbContext.Database.MigrateAsync();
}

await DbInitializer.InitializeAsync(app.Services);

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseStaticFiles();
app.UseHttpsRedirection();
app.UseCors("Frontend");
app.UseAuthentication();
app.UseAuthorization();

var api = app.MapGroup("/api/v1");
api.MapAuthEndpoints();
api.MapBranchEndpoints();
api.MapUserEndpoints();
api.MapCategoryEndpoints();
api.MapProductEndpoints();
api.MapUnitEndpoints();
api.MapRawMaterialEndpoints();
api.MapStockEndpoints();
api.MapPurchaseEndpoints();
api.MapStockOpnameEndpoints();
api.MapStockTransferEndpoints();
api.MapDailyShiftEndpoints();
api.MapOrderEndpoints();
api.MapExpenseEndpoints();
api.MapReportEndpoints();

app.Run();

public partial class Program;
