using MultiTenant.BuildingBlocks.Application;
using MultiTenant.Host.Infrastructure;
using MultiTenant.Modules.Identity.Application.Services;
using MultiTenant.Modules.Identity.Contracts;

namespace MultiTenant.Host.Endpoints;

public static class IdentityEndpoints
{
    public static void MapIdentityEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/identity")
            .WithTags("Identity")
            .RequireAuthorization();

        group.MapGet("/members", async (
            [AsParameters] PagedQuery query,
            IIdentityAdminService service,
            CancellationToken ct) =>
        {
            return Results.Ok(await service.ListMembersAsync(query, ct));
        })
        .WithName("ListMembers")
        .RequirePermission(IdentityPermissions.MemberRead)
        .Produces<PagedResult<MemberDto>>();

        group.MapPost("/members", async (
            AddMemberRequest request,
            IIdentityAdminService service,
            CancellationToken ct) =>
        {
            var created = await service.AddMemberAsync(request, ct);
            return Results.Created($"/api/v1/identity/members/{created.MembershipId}", created);
        })
        .WithName("AddMember")
        .RequirePermission(IdentityPermissions.MemberManage)
        .WithValidation<AddMemberRequest>()
        .Produces<MemberDto>(201)
        .ProducesProblem(400)
        .ProducesProblem(409);

        group.MapPut("/members/{membershipId:guid}", async (
            Guid membershipId,
            UpdateMemberRequest request,
            IIdentityAdminService service,
            CancellationToken ct) =>
        {
            return Results.Ok(await service.UpdateMemberAsync(membershipId, request, ct));
        })
        .WithName("UpdateMember")
        .RequirePermission(IdentityPermissions.MemberManage)
        .WithValidation<UpdateMemberRequest>()
        .Produces<MemberDto>()
        .ProducesProblem(404)
        .ProducesProblem(409);

        group.MapDelete("/members/{membershipId:guid}", async (
            Guid membershipId,
            IIdentityAdminService service,
            CancellationToken ct) =>
        {
            await service.RemoveMemberAsync(membershipId, ct);
            return Results.NoContent();
        })
        .WithName("RemoveMember")
        .RequirePermission(IdentityPermissions.MemberManage)
        .Produces(204)
        .ProducesProblem(404);

        group.MapGet("/roles", async (IIdentityAdminService service, CancellationToken ct) =>
        {
            return Results.Ok(await service.ListRolesAsync(ct));
        })
        .WithName("ListRoles")
        .RequirePermission(IdentityPermissions.RoleRead)
        .Produces<IReadOnlyList<RoleDto>>();

        group.MapPost("/roles", async (
            CreateRoleRequest request,
            IIdentityAdminService service,
            CancellationToken ct) =>
        {
            var created = await service.CreateRoleAsync(request, ct);
            return Results.Created($"/api/v1/identity/roles/{created.Id}", created);
        })
        .WithName("CreateRole")
        .RequirePermission(IdentityPermissions.RoleManage)
        .WithValidation<CreateRoleRequest>()
        .Produces<RoleDto>(201)
        .ProducesProblem(400)
        .ProducesProblem(409);

        group.MapPut("/roles/{roleId:guid}", async (
            Guid roleId,
            UpdateRoleRequest request,
            IIdentityAdminService service,
            CancellationToken ct) =>
        {
            return Results.Ok(await service.UpdateRoleAsync(roleId, request, ct));
        })
        .WithName("UpdateRole")
        .RequirePermission(IdentityPermissions.RoleManage)
        .WithValidation<UpdateRoleRequest>()
        .Produces<RoleDto>()
        .ProducesProblem(404)
        .ProducesProblem(409);

        group.MapDelete("/roles/{roleId:guid}", async (
            Guid roleId,
            IIdentityAdminService service,
            CancellationToken ct) =>
        {
            await service.DeleteRoleAsync(roleId, ct);
            return Results.NoContent();
        })
        .WithName("DeleteRole")
        .RequirePermission(IdentityPermissions.RoleManage)
        .Produces(204);

        group.MapGet("/permissions", (IIdentityAdminService service) =>
        {
            return Results.Ok(service.ListPermissions());
        })
        .WithName("ListPermissions")
        .RequirePermission(IdentityPermissions.RoleRead)
        .Produces<IReadOnlyList<PermissionCatalogDto>>();
    }
}
