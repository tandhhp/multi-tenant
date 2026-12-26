using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MultiTenant.BuildingBlocks.Infrastructure.Persistence;
using MultiTenant.Modules.Tenancy.Application.Services;
using MultiTenant.Modules.Tenancy.Application.Validators;
using MultiTenant.Modules.Tenancy.Contracts;
using MultiTenant.Modules.Tenancy.Infrastructure.Persistence;
using MultiTenant.Modules.Tenancy.Infrastructure.Services;

namespace MultiTenant.Modules.Tenancy.Infrastructure;

public static class TenancyModuleRegistration
{
    public static IServiceCollection AddTenancyModule(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<TenancyDbContext>((sp, options) =>
        {
            options.UseSqlServer(connectionString, sql =>
            {
                sql.MigrationsHistoryTable("__EFMigrationsHistory", "tenancy");
            });
            options.AddInterceptors(
                sp.GetRequiredService<AuditAndSoftDeleteSaveChangesInterceptor>(),
                sp.GetRequiredService<SqlServerTenantSessionInterceptor>());
        });

        services.AddScoped<IValidator<CreateTenantRequest>, CreateTenantRequestValidator>();
        services.AddScoped<IValidator<UpdateTenantRequest>, UpdateTenantRequestValidator>();
        services.AddScoped<IValidator<AddTenantDomainRequest>, AddTenantDomainRequestValidator>();
        services.AddScoped<TenancyService>();
        services.AddScoped<ITenancyAdminService>(sp => sp.GetRequiredService<TenancyService>());
        services.AddScoped<ITenantQueryService>(sp => sp.GetRequiredService<TenancyService>());

        return services;
    }
}
