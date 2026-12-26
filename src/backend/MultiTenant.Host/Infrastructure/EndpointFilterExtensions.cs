using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using MultiTenant.BuildingBlocks.Application;
using MultiTenant.Modules.Tenancy.Contracts;

namespace MultiTenant.Host.Infrastructure;

public static class EndpointFilterExtensions
{
    public static RouteHandlerBuilder RequirePermission(this RouteHandlerBuilder builder, string permission)
    {
        return builder.AddEndpointFilter(async (context, next) =>
        {
            var currentUser = context.HttpContext.RequestServices.GetRequiredService<ICurrentUser>();
            if (!currentUser.IsAuthenticated)
                return Results.Unauthorized();

            if (!currentUser.HasPermission(permission))
            {
                return Results.Problem(
                    statusCode: StatusCodes.Status403Forbidden,
                    title: "Forbidden",
                    detail: $"Missing required permission '{permission}'.",
                    extensions: new Dictionary<string, object?> { ["code"] = "identity.forbidden", ["permission"] = permission });
            }

            return await next(context);
        });
    }

    public static RouteHandlerBuilder RequireSuperAdmin(this RouteHandlerBuilder builder)
    {
        return builder.AddEndpointFilter(async (context, next) =>
        {
            var currentUser = context.HttpContext.RequestServices.GetRequiredService<ICurrentUser>();
            if (!currentUser.IsAuthenticated)
                return Results.Unauthorized();

            if (!currentUser.IsSuperAdmin)
            {
                return Results.Problem(
                    statusCode: StatusCodes.Status403Forbidden,
                    title: "Forbidden",
                    detail: "SuperAdmin privileges are required.",
                    extensions: new Dictionary<string, object?> { ["code"] = "identity.super_admin_required" });
            }

            return await next(context);
        });
    }

    public static RouteHandlerBuilder RequireModule(this RouteHandlerBuilder builder, string moduleCode)
    {
        return builder.AddEndpointFilter(async (context, next) =>
        {
            var tenantContext = context.HttpContext.RequestServices.GetRequiredService<ITenantContext>();
            if (!tenantContext.TenantId.HasValue)
            {
                return Results.Problem(
                    statusCode: StatusCodes.Status400BadRequest,
                    title: "Bad Request",
                    detail: "X-Tenant-Id header is required.",
                    extensions: new Dictionary<string, object?> { ["code"] = "tenancy.tenant_required" });
            }

            var tenantQuery = context.HttpContext.RequestServices.GetRequiredService<ITenantQueryService>();
            var enabled = await tenantQuery.IsModuleEnabledAsync(tenantContext.TenantId.Value, moduleCode, context.HttpContext.RequestAborted);
            if (!enabled)
            {
                return Results.Problem(
                    statusCode: StatusCodes.Status403Forbidden,
                    title: "Module Disabled",
                    detail: $"Module '{moduleCode}' is not enabled for this website.",
                    extensions: new Dictionary<string, object?> { ["code"] = "tenancy.module_disabled", ["module"] = moduleCode });
            }

            return await next(context);
        });
    }

    public static RouteHandlerBuilder WithValidation<TRequest>(this RouteHandlerBuilder builder)
        where TRequest : class
    {
        return builder.AddEndpointFilter(async (context, next) =>
        {
            var validator = context.HttpContext.RequestServices.GetService<IValidator<TRequest>>();
            if (validator is not null)
            {
                var arg = context.Arguments.OfType<TRequest>().FirstOrDefault();
                if (arg is not null)
                {
                    var result = await validator.ValidateAsync(arg, context.HttpContext.RequestAborted);
                    if (!result.IsValid)
                        throw new ValidationException(result.Errors);
                }
            }

            return await next(context);
        });
    }
}
