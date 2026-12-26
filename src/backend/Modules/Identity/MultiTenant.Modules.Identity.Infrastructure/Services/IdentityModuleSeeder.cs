using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using MultiTenant.BuildingBlocks.Application;
using MultiTenant.BuildingBlocks.Infrastructure.Persistence;
using MultiTenant.Modules.Identity.Application.Services;
using MultiTenant.Modules.Identity.Contracts;
using MultiTenant.Modules.Identity.Domain.Entities;
using MultiTenant.Modules.Identity.Infrastructure.Persistence;

namespace MultiTenant.Modules.Identity.Infrastructure.Services;

public static class IdentityModuleSeeder
{
    public static async Task SeedAndApplyRlsAsync(
        IdentityDbContext db,
        ITenantContext tenantContext,
        IPasswordHasher passwordHasher,
        IConfiguration configuration,
        CancellationToken ct = default)
    {
        using var _ = tenantContext.BeginSystemBypass();

        await db.Database.ExecuteSqlRawAsync(SqlServerRlsSql.EnsureRlsFunctionSql, ct);
        await db.Database.ExecuteSqlRawAsync(SqlServerRlsSql.EnsureTablePolicySql("identity", "TenantMemberships"), ct);
        await db.Database.ExecuteSqlRawAsync(SqlServerRlsSql.EnsureTablePolicySql("identity", "MemberRoles"), ct);

        if (!await db.Roles.AnyAsync(r => r.TenantId == null && r.Code == "tenant_admin", ct))
        {
            var adminRole = new Role(null, "tenant_admin", "Quản trị Website", isSystem: true);
            db.Roles.Add(adminRole);

            foreach (var perm in IdentityPermissions.All.Where(p =>
                p.Code is IdentityPermissions.MemberRead or IdentityPermissions.MemberManage
                    or IdentityPermissions.RoleRead or IdentityPermissions.RoleManage
                    or "tenancy.module.read"))
            {
                db.RolePermissions.Add(new RolePermission(adminRole.Id, perm.Code));
            }
        }

        if (!await db.Roles.AnyAsync(r => r.TenantId == null && r.Code == "tenant_viewer", ct))
        {
            var viewerRole = new Role(null, "tenant_viewer", "Xem thông tin Website", isSystem: true);
            db.Roles.Add(viewerRole);
            db.RolePermissions.Add(new RolePermission(viewerRole.Id, IdentityPermissions.MemberRead));
            db.RolePermissions.Add(new RolePermission(viewerRole.Id, IdentityPermissions.RoleRead));
            db.RolePermissions.Add(new RolePermission(viewerRole.Id, "tenancy.module.read"));
        }

        if (!await db.Users.AnyAsync(u => u.IsSuperAdmin, ct))
        {
            var seedEmail = configuration["Seed:SuperAdminEmail"];
            var seedPassword = configuration["Seed:SuperAdminPassword"];

            if (!string.IsNullOrWhiteSpace(seedEmail) && !string.IsNullOrWhiteSpace(seedPassword))
            {
                var admin = new User(seedEmail, passwordHasher.Hash(seedPassword), "Platform SuperAdmin", isSuperAdmin: true);
                db.Users.Add(admin);
            }
        }

        await db.SaveChangesAsync(ct);
    }
}
