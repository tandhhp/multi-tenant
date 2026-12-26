using Microsoft.AspNetCore.Mvc;
using MultiTenant.BuildingBlocks.Application;
using MultiTenant.BuildingBlocks.Domain;
using MultiTenant.Modules.Identity.Contracts;

namespace MultiTenant.Host.Infrastructure;

public sealed class TenantResolutionMiddleware(RequestDelegate next)
{
    public const string TenantHeaderName = "X-Tenant-Id";

    public async Task InvokeAsync(
        HttpContext context,
        ITenantContext tenantContext,
        ICurrentUser currentUser,
        ITenantAccessService tenantAccessService)
    {
        if (context.Request.Headers.TryGetValue(TenantHeaderName, out var headerValues))
        {
            var raw = headerValues.FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(raw))
            {
                if (!Guid.TryParse(raw, out var tenantId) || tenantId == Guid.Empty)
                {
                    await WriteProblemAsync(context, 400, "tenancy.invalid_tenant_header", "X-Tenant-Id header must be a valid non-empty GUID.");
                    return;
                }

                if (currentUser.IsAuthenticated && currentUser.UserId.HasValue)
                {
                    var access = await tenantAccessService.CheckAccessAsync(currentUser.UserId.Value, tenantId, context.RequestAborted);
                    if (!access.HasAccess)
                    {
                        await WriteProblemAsync(context, 403, "tenancy.tenant_access_denied", "You do not have access to the requested website.");
                        return;
                    }

                    if (currentUser is HttpCurrentUser httpUser)
                    {
                        httpUser.SetPermissions(access.Permissions);
                    }
                }

                tenantContext.SetTenant(tenantId);
            }
        }

        await next(context);
    }

    private static async Task WriteProblemAsync(HttpContext context, int statusCode, string code, string detail)
    {
        context.Response.StatusCode = statusCode;
        var problem = new ProblemDetails
        {
            Status = statusCode,
            Title = statusCode == 403 ? "Forbidden" : "Bad Request",
            Detail = detail,
            Instance = context.Request.Path,
            Extensions = { ["code"] = code, ["traceId"] = context.TraceIdentifier }
        };
        await context.Response.WriteAsJsonAsync(problem);
    }
}
