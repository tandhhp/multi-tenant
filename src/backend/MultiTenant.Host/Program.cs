using System.Text;
using Hangfire;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.IdentityModel.Tokens;
using MultiTenant.BuildingBlocks.Application;
using MultiTenant.BuildingBlocks.Infrastructure.Events;
using MultiTenant.BuildingBlocks.Infrastructure.Persistence;
using MultiTenant.BuildingBlocks.Infrastructure.Tenancy;
using MultiTenant.Host.Endpoints;
using MultiTenant.Host.Infrastructure;
using MultiTenant.Modules.Identity.Application.Services;
using MultiTenant.Modules.Identity.Infrastructure;
using MultiTenant.Modules.Identity.Infrastructure.Persistence;
using MultiTenant.Modules.Identity.Infrastructure.Services;
using MultiTenant.Modules.Tenancy.Infrastructure;
using MultiTenant.Modules.Tenancy.Infrastructure.Persistence;
using MultiTenant.Modules.Tenancy.Infrastructure.Services;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection is required.");

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ITenantContext, TenantContext>();
builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();
builder.Services.AddScoped<IIntegrationEventPublisher, InProcessIntegrationEventPublisher>();
builder.Services.AddScoped<AuditAndSoftDeleteSaveChangesInterceptor>();
builder.Services.AddScoped<SqlServerTenantSessionInterceptor>();

var redisConnection = builder.Configuration.GetConnectionString("Redis");
if (!string.IsNullOrWhiteSpace(redisConnection))
{
    builder.Services.AddStackExchangeRedisCache(options =>
    {
        options.Configuration = redisConnection;
        options.InstanceName = "MultiTenant:";
    });
}
else
{
    builder.Services.AddDistributedMemoryCache();
}

builder.Services.AddTenancyModule(connectionString);
builder.Services.AddIdentityModule(builder.Configuration, connectionString);

var hangfireEnabled = builder.Configuration.GetValue<bool>("Hangfire:Enabled");
if (hangfireEnabled)
{
    builder.Services.AddHangfire(config => config
        .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
        .UseSimpleAssemblyNameTypeSerializer()
        .UseRecommendedSerializerSettings()
        .UseSqlServerStorage(connectionString));
    builder.Services.AddHangfireServer();
}

var jwtSection = builder.Configuration.GetSection(JwtOptions.SectionName);
var jwtIssuer = jwtSection["Issuer"] ?? "MultiTenant.Platform";
var jwtAudience = jwtSection["Audience"] ?? "MultiTenant.Clients";
var jwtKey = jwtSection["SigningKey"];
if (string.IsNullOrWhiteSpace(jwtKey) || jwtKey.Length < 32)
{
    if (builder.Environment.IsDevelopment())
    {
        jwtKey = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(48));
        builder.Configuration["Jwt:SigningKey"] = jwtKey;
    }
    else
    {
        throw new InvalidOperationException("Jwt:SigningKey must be configured with at least 32 characters.");
    }
}

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtIssuer,
            ValidAudience = jwtAudience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            ClockSkew = TimeSpan.FromSeconds(30)
        };
    });

builder.Services.AddAuthorization();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddOpenApi();

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? ["http://localhost:8000", "http://localhost:3000"];

builder.Services.AddCors(options =>
{
    options.AddPolicy("PlatformCors", policy =>
        policy.WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials());
});

var app = builder.Build();

app.UseExceptionHandler();
app.UseCors("PlatformCors");
app.UseAuthentication();
app.UseMiddleware<TenantResolutionMiddleware>();
app.UseAuthorization();

if (hangfireEnabled)
{
    app.UseHangfireDashboard("/hangfire");
}

app.MapOpenApi();
app.MapScalarApiReference();

app.MapAuthEndpoints();
app.MapTenancyEndpoints();
app.MapIdentityEndpoints();

app.MapGet("/health", () => Results.Ok(new { status = "healthy", utcNow = DateTime.UtcNow }))
    .AllowAnonymous()
    .WithTags("System");

if (app.Configuration.GetValue("Database:AutoInitialize", true))
{
    await InitializeDatabaseAsync(app.Services, app.Configuration);
}

app.Run();

static async Task InitializeDatabaseAsync(IServiceProvider rootServices, IConfiguration configuration)
{
    using var scope = rootServices.CreateScope();
    var sp = scope.ServiceProvider;
    var tenantContext = sp.GetRequiredService<ITenantContext>();
    using var _ = tenantContext.BeginSystemBypass();

    var tenancyDb = sp.GetRequiredService<TenancyDbContext>();
    await EnsureModuleTablesAsync(tenancyDb, "tenancy", "Tenants");
    await TenancyModuleSeeder.SeedAndApplyRlsAsync(tenancyDb, tenantContext);

    var identityDb = sp.GetRequiredService<IdentityDbContext>();
    await EnsureModuleTablesAsync(identityDb, "identity", "Users");
    var passwordHasher = sp.GetRequiredService<IPasswordHasher>();
    await IdentityModuleSeeder.SeedAndApplyRlsAsync(identityDb, tenantContext, passwordHasher, configuration);
}

static async Task EnsureModuleTablesAsync(DbContext db, string schema, string sentinelTable)
{
    var creator = db.GetService<IRelationalDatabaseCreator>();
    if (!await creator.ExistsAsync())
    {
        await creator.CreateAsync();
    }

    await db.Database.ExecuteSqlAsync(
        $"IF NOT EXISTS (SELECT 1 FROM sys.schemas WHERE name = {schema}) BEGIN DECLARE @sql nvarchar(200) = N'CREATE SCHEMA ' + QUOTENAME({schema}); EXEC(@sql); END");

    var conn = db.Database.GetDbConnection();
    if (conn.State != System.Data.ConnectionState.Open)
        await conn.OpenAsync();

    await using var cmd = conn.CreateCommand();
    cmd.CommandText = $"SELECT CASE WHEN OBJECT_ID(N'[{schema}].[{sentinelTable}]', N'U') IS NULL THEN 0 ELSE 1 END";
    var exists = Convert.ToInt32(await cmd.ExecuteScalarAsync()) == 1;

    if (!exists)
    {
        await creator.CreateTablesAsync();
    }

    await db.Database.CloseConnectionAsync();
}

public partial class Program;
