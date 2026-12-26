using MultiTenant.BuildingBlocks.Application;
using MultiTenant.Modules.Tenancy.Contracts;

namespace MultiTenant.Modules.Identity.Contracts;

public static class IdentityPermissions
{
    public const string MemberRead = "identity.member.read";
    public const string MemberManage = "identity.member.manage";
    public const string RoleRead = "identity.role.read";
    public const string RoleManage = "identity.role.manage";

    public static IReadOnlyList<PermissionDefinition> All { get; } =
    [
        new(TenancyPermissions.TenantRead, "core.tenancy", "Xem danh sách và chi tiết website"),
        new(TenancyPermissions.TenantCreate, "core.tenancy", "Tạo website mới"),
        new(TenancyPermissions.TenantUpdate, "core.tenancy", "Cập nhật thông tin website"),
        new(TenancyPermissions.TenantDelete, "core.tenancy", "Xóa mềm website"),
        new(TenancyPermissions.DomainManage, "core.tenancy", "Quản lý tên miền website"),
        new(TenancyPermissions.ModuleRead, "core.tenancy", "Xem danh sách phân hệ của website"),
        new(TenancyPermissions.ModuleToggle, "core.tenancy", "Bật/tắt phân hệ của website"),
        new(MemberRead, "core.identity", "Xem danh sách thành viên website"),
        new(MemberManage, "core.identity", "Thêm/sửa/xóa thành viên website"),
        new(RoleRead, "core.identity", "Xem danh sách vai trò và quyền"),
        new(RoleManage, "core.identity", "Tạo/sửa/xóa vai trò và gán quyền")
    ];
}

public sealed record TenantAccessResult(
    bool HasAccess,
    IReadOnlySet<string> Permissions);

public interface ITenantAccessService
{
    Task<TenantAccessResult> CheckAccessAsync(Guid userId, Guid tenantId, CancellationToken ct = default);
}
