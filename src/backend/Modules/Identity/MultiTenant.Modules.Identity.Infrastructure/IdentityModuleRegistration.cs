using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MultiTenant.BuildingBlocks.Infrastructure.Persistence;
using MultiTenant.Modules.Identity.Application.Services;
using MultiTenant.Modules.Identity.Application.Validators;
using MultiTenant.Modules.Identity.Contracts;
using MultiTenant.Modules.Identity.Infrastructure.Persistence;
using MultiTenant.Modules.Identity.Infrastructure.Services;

namespace MultiTenant.Modules.Identity.Infrastructure;

public static class IdentityModuleRegistration
{
    public static IServiceCollection AddIdentityModule(
        this IServiceCollection services,
        IConfiguration configuration,
        string connectionString)
    {
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));

        services.AddDbContext<IdentityDbContext>((sp, options) =>
        {
            options.UseSqlServer(connectionString, sql =>
            {
                sql.MigrationsHistoryTable("__EFMigrationsHistory", "identity");
            });
            options.AddInterceptors(
                sp.GetRequiredService<AuditAndSoftDeleteSaveChangesInterceptor>(),
                sp.GetRequiredService<SqlServerTenantSessionInterceptor>());
        });

        services.AddScoped<IValidator<LoginRequest>, LoginRequestValidator>();
        services.AddScoped<IValidator<AddMemberRequest>, AddMemberRequestValidator>();
        services.AddScoped<IValidator<UpdateMemberRequest>, UpdateMemberRequestValidator>();
        services.AddScoped<IValidator<CreateRoleRequest>, CreateRoleRequestValidator>();
        services.AddScoped<IValidator<UpdateRoleRequest>, UpdateRoleRequestValidator>();

        services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
        services.AddSingleton<IJwtTokenService, JwtTokenService>();

        services.AddScoped<IdentityServices>();
        services.AddScoped<IAuthService>(sp => sp.GetRequiredService<IdentityServices>());
        services.AddScoped<IIdentityAdminService>(sp => sp.GetRequiredService<IdentityServices>());
        services.AddScoped<ITenantAccessService>(sp => sp.GetRequiredService<IdentityServices>());

        return services;
    }
}
