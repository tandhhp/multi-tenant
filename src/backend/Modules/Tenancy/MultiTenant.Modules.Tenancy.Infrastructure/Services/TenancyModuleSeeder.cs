using Microsoft.EntityFrameworkCore;
using MultiTenant.BuildingBlocks.Application;
using MultiTenant.BuildingBlocks.Infrastructure.Persistence;
using MultiTenant.Modules.Tenancy.Domain.Entities;
using MultiTenant.Modules.Tenancy.Infrastructure.Persistence;

namespace MultiTenant.Modules.Tenancy.Infrastructure.Services;

public static class TenancyModuleSeeder
{
    private static readonly (string Code, string Name, string Category, bool IsCore, string DependsOnJson)[] Catalog =
    [
        ("core.tenancy", "Quản lý Website & Phân hệ", "Core", true, "[]"),
        ("core.identity", "Người dùng & Phân quyền", "Core", true, "[]"),
        ("cms", "CMS (Trang & Bài viết)", "Content", false, "[]"),
        ("media", "Media (Quản lý tệp)", "Content", false, "[]"),
        ("forms", "Forms & Leads", "Marketing", false, "[]"),
        ("commerce", "Commerce (Sản phẩm & Đơn hàng)", "Commerce", false, "[\"media\"]"),
        ("billing", "Thanh toán & Tài chính", "Finance", false, "[]"),
        ("booking", "Dịch vụ & Đặt lịch", "Operations", false, "[\"billing\"]"),
        ("documents", "Văn bản & Tài liệu", "Content", false, "[\"media\"]"),
        ("events", "Sự kiện", "Operations", false, "[\"media\"]"),
        ("education", "Giáo dục & Đào tạo", "Vertical", false, "[\"media\",\"cms\"]"),
        ("recruitment", "Tuyển dụng & Việc làm", "Vertical", false, "[\"forms\"]"),
        ("support", "Hỗ trợ khách hàng & Chăm sóc người dùng", "Operations", false, "[]"),
        ("travel", "Du lịch & Đặt phòng", "Vertical", false, "[\"media\",\"billing\"]"),
        ("places", "Địa điểm ăn chơi", "Vertical", false, "[\"media\"]")
    ];

    public static async Task SeedAndApplyRlsAsync(
        TenancyDbContext db,
        ITenantContext tenantContext,
        CancellationToken ct = default)
    {
        using var _ = tenantContext.BeginSystemBypass();

        await db.Database.ExecuteSqlRawAsync(SqlServerRlsSql.EnsureRlsFunctionSql, ct);
        await db.Database.ExecuteSqlRawAsync(SqlServerRlsSql.EnsureTablePolicySql("tenancy", "TenantDomains"), ct);
        await db.Database.ExecuteSqlRawAsync(SqlServerRlsSql.EnsureTablePolicySql("tenancy", "TenantModules"), ct);

        var existingDefs = await db.ModuleDefinitions.ToDictionaryAsync(x => x.Code, ct);
        foreach (var item in Catalog)
        {
            if (existingDefs.TryGetValue(item.Code, out var def))
            {
                def.UpdateMetadata(item.Name, item.Category, item.IsCore, item.DependsOnJson);
            }
            else
            {
                db.ModuleDefinitions.Add(new ModuleDefinition(item.Code, item.Name, item.Category, item.IsCore, item.DependsOnJson));
            }
        }

        if (!await db.Tenants.AnyAsync(ct))
        {
            var defaultTenant = new Tenant("default", "Website Mặc định", "vi-VN");
            db.Tenants.Add(defaultTenant);
            db.TenantDomains.Add(new TenantDomain(defaultTenant.Id, "localhost", isPrimary: true, isVerified: true));
            db.TenantModules.Add(new TenantModule(defaultTenant.Id, "core.tenancy", true));
            db.TenantModules.Add(new TenantModule(defaultTenant.Id, "core.identity", true));
            db.TenantModules.Add(new TenantModule(defaultTenant.Id, "cms", true));
        }

        await db.SaveChangesAsync(ct);
    }
}
