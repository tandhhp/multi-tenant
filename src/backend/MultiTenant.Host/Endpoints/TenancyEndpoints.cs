using Microsoft.AspNetCore.Mvc;
using MultiTenant.BuildingBlocks.Application;
using MultiTenant.Host.Infrastructure;
using MultiTenant.Modules.Tenancy.Application.Services;
using MultiTenant.Modules.Tenancy.Contracts;

namespace MultiTenant.Host.Endpoints;

public static class TenancyEndpoints
{
    public static void MapTenancyEndpoints(this IEndpointRouteBuilder app)
    {
        var platform = app.MapGroup("/api/v1").WithTags("Tenancy").RequireAuthorization();

        platform.MapGet("/tenants", async (
            [AsParameters] PagedQuery query,
            ITenancyAdminService service,
            CancellationToken ct) =>
        {
            return Results.Ok(await service.ListTenantsAsync(query, ct));
        })
        .WithName("ListTenants")
        .RequireSuperAdmin()
        .RequirePermission(TenancyPermissions.TenantRead)
        .Produces<PagedResult<TenantDto>>();

        platform.MapGet("/tenants/{id:guid}", async (Guid id, ITenancyAdminService service, CancellationToken ct) =>
        {
            return Results.Ok(await service.GetTenantAsync(id, ct));
        })
        .WithName("GetTenant")
        .RequireSuperAdmin()
        .RequirePermission(TenancyPermissions.TenantRead)
        .Produces<TenantDto>()
        .ProducesProblem(404);

        platform.MapPost("/tenants", async (CreateTenantRequest request, ITenancyAdminService service, CancellationToken ct) =>
        {
            var created = await service.CreateTenantAsync(request, ct);
            return Results.Created($"/api/v1/tenants/{created.Id}", created);
        })
        .WithName("CreateTenant")
        .RequireSuperAdmin()
        .RequirePermission(TenancyPermissions.TenantCreate)
        .WithValidation<CreateTenantRequest>()
        .Produces<TenantDto>(201)
        .ProducesProblem(400)
        .ProducesProblem(409);

        platform.MapPut("/tenants/{id:guid}", async (Guid id, UpdateTenantRequest request, ITenancyAdminService service, CancellationToken ct) =>
        {
            return Results.Ok(await service.UpdateTenantAsync(id, request, ct));
        })
        .WithName("UpdateTenant")
        .RequireSuperAdmin()
        .RequirePermission(TenancyPermissions.TenantUpdate)
        .WithValidation<UpdateTenantRequest>()
        .Produces<TenantDto>()
        .ProducesProblem(404)
        .ProducesProblem(409);

        platform.MapDelete("/tenants/{id:guid}", async (Guid id, ITenancyAdminService service, CancellationToken ct) =>
        {
            await service.DeleteTenantAsync(id, ct);
            return Results.NoContent();
        })
        .WithName("DeleteTenant")
        .RequireSuperAdmin()
        .RequirePermission(TenancyPermissions.TenantDelete)
        .Produces(204)
        .ProducesProblem(404);

        platform.MapGet("/tenants/{id:guid}/domains", async (Guid id, ITenancyAdminService service, CancellationToken ct) =>
        {
            return Results.Ok(await service.ListDomainsAsync(id, ct));
        })
        .WithName("ListTenantDomains")
        .RequireSuperAdmin()
        .RequirePermission(TenancyPermissions.DomainManage)
        .Produces<IReadOnlyList<TenantDomainDto>>();

        platform.MapPost("/tenants/{id:guid}/domains", async (Guid id, AddTenantDomainRequest request, ITenancyAdminService service, CancellationToken ct) =>
        {
            var created = await service.AddDomainAsync(id, request, ct);
            return Results.Created($"/api/v1/tenants/{id}/domains/{created.Id}", created);
        })
        .WithName("AddTenantDomain")
        .RequireSuperAdmin()
        .RequirePermission(TenancyPermissions.DomainManage)
        .WithValidation<AddTenantDomainRequest>()
        .Produces<TenantDomainDto>(201)
        .ProducesProblem(409);

        platform.MapDelete("/tenants/{id:guid}/domains/{domainId:guid}", async (Guid id, Guid domainId, ITenancyAdminService service, CancellationToken ct) =>
        {
            await service.RemoveDomainAsync(id, domainId, ct);
            return Results.NoContent();
        })
        .WithName("RemoveTenantDomain")
        .RequireSuperAdmin()
        .RequirePermission(TenancyPermissions.DomainManage)
        .Produces(204);

        platform.MapGet("/modules", async (ITenancyAdminService service, CancellationToken ct) =>
        {
            return Results.Ok(await service.ListModuleCatalogAsync(ct));
        })
        .WithName("ListModuleCatalog")
        .RequirePermission(TenancyPermissions.ModuleRead)
        .Produces<IReadOnlyList<ModuleCatalogDto>>();

        platform.MapGet("/tenants/{id:guid}/modules", async (Guid id, ITenancyAdminService service, CancellationToken ct) =>
        {
            return Results.Ok(await service.ListTenantModulesAsync(id, ct));
        })
        .WithName("ListTenantModules")
        .RequireSuperAdmin()
        .RequirePermission(TenancyPermissions.ModuleRead)
        .Produces<IReadOnlyList<TenantModuleStateDto>>();

        platform.MapPut("/tenants/{id:guid}/modules/{moduleCode}", async (
            Guid id,
            string moduleCode,
            ToggleTenantModuleRequest request,
            ITenancyAdminService service,
            CancellationToken ct) =>
        {
            return Results.Ok(await service.ToggleTenantModuleAsync(id, moduleCode, request, ct));
        })
        .WithName("ToggleTenantModule")
        .RequireSuperAdmin()
        .RequirePermission(TenancyPermissions.ModuleToggle)
        .Produces<TenantModuleStateDto>()
        .ProducesProblem(400)
        .ProducesProblem(404);

        platform.MapGet("/tenant/modules", async (
            ITenantContext tenantContext,
            ITenancyAdminService service,
            CancellationToken ct) =>
        {
            if (!tenantContext.TenantId.HasValue)
                return Results.Problem(statusCode: 400, title: "Bad Request", detail: "X-Tenant-Id header is required.");

            return Results.Ok(await service.ListTenantModulesAsync(tenantContext.TenantId.Value, ct));
        })
        .WithName("ListCurrentTenantModules")
        .RequirePermission(TenancyPermissions.ModuleRead)
        .Produces<IReadOnlyList<TenantModuleStateDto>>();

        app.MapGet("/api/v1/public/site-context", async (
            HttpContext httpContext,
            [FromQuery] string? host,
            ITenantQueryService tenantQuery,
            CancellationToken ct) =>
        {
            var resolvedHost = !string.IsNullOrWhiteSpace(host)
                ? host
                : httpContext.Request.Headers["X-Forwarded-Host"].FirstOrDefault()
                  ?? httpContext.Request.Host.Host;

            var site = await tenantQuery.GetPublicSiteContextByHostAsync(resolvedHost, ct);
            if (site is null)
            {
                return Results.Problem(
                    statusCode: 404,
                    title: "Website Not Found",
                    detail: $"No website is configured for host '{resolvedHost}'.",
                    extensions: new Dictionary<string, object?> { ["code"] = "tenancy.site_not_found" });
            }

            return Results.Ok(site);
        })
        .WithTags("Public")
        .WithName("GetPublicSiteContext")
        .AllowAnonymous()
        .Produces<PublicSiteContextDto>()
        .ProducesProblem(404);
    }
}
