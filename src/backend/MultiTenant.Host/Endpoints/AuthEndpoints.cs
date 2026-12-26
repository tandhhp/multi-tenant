using MultiTenant.BuildingBlocks.Application;
using MultiTenant.Host.Infrastructure;
using MultiTenant.Modules.Identity.Application.Services;

namespace MultiTenant.Host.Endpoints;

public static class AuthEndpoints
{
    public static void MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/auth").WithTags("Auth");

        group.MapPost("/login", async (LoginRequest request, IAuthService authService, CancellationToken ct) =>
        {
            var result = await authService.LoginAsync(request, ct);
            return Results.Ok(result);
        })
        .WithName("AuthLogin")
        .WithValidation<LoginRequest>()
        .AllowAnonymous()
        .Produces<LoginResponse>()
        .ProducesProblem(400)
        .ProducesProblem(401);

        group.MapPost("/refresh", async (RefreshTokenRequest request, IAuthService authService, CancellationToken ct) =>
        {
            var result = await authService.RefreshAsync(request, ct);
            return Results.Ok(result);
        })
        .WithName("AuthRefresh")
        .AllowAnonymous()
        .Produces<LoginResponse>()
        .ProducesProblem(401);

        group.MapPost("/logout", async (RefreshTokenRequest request, IAuthService authService, CancellationToken ct) =>
        {
            await authService.LogoutAsync(request, ct);
            return Results.NoContent();
        })
        .WithName("AuthLogout")
        .AllowAnonymous()
        .Produces(204);

        group.MapGet("/me", async (ICurrentUser currentUser, ITenantContext tenantContext, IAuthService authService, CancellationToken ct) =>
        {
            if (!currentUser.UserId.HasValue)
                return Results.Unauthorized();

            var me = await authService.GetMeAsync(currentUser.UserId.Value, tenantContext.TenantId, ct);
            return Results.Ok(me);
        })
        .WithName("AuthMe")
        .RequireAuthorization()
        .Produces<MeResponse>()
        .Produces(401);
    }
}
