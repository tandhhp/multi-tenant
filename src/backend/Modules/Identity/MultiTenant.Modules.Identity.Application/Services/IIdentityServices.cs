using MultiTenant.BuildingBlocks.Application;
using MultiTenant.Modules.Identity.Domain.Entities;

namespace MultiTenant.Modules.Identity.Application.Services;

public sealed record LoginRequest(string Email, string Password);

public sealed record RefreshTokenRequest(string RefreshToken);

public sealed record AccessibleTenantDto(
    Guid TenantId,
    string Code,
    string Name,
    string DefaultLocale);

public sealed record UserProfileDto(
    Guid Id,
    string Email,
    string FullName,
    bool IsSuperAdmin);

public sealed record LoginResponse(
    string AccessToken,
    string RefreshToken,
    DateTime ExpiresAtUtc,
    UserProfileDto User,
    IReadOnlyList<AccessibleTenantDto> Tenants);

public sealed record MeResponse(
    UserProfileDto User,
    Guid? CurrentTenantId,
    IReadOnlyList<AccessibleTenantDto> Tenants,
    IReadOnlyList<string> Permissions);

public sealed record MemberDto(
    Guid MembershipId,
    Guid UserId,
    string Email,
    string FullName,
    string Status,
    IReadOnlyList<RoleSummaryDto> Roles,
    DateTime CreatedAtUtc,
    string RowVersion);

public sealed record RoleSummaryDto(Guid Id, string Code, string Name);

public sealed record AddMemberRequest(
    string Email,
    string FullName,
    string? InitialPassword,
    IReadOnlyList<Guid> RoleIds);

public sealed record UpdateMemberRequest(
    MembershipStatus Status,
    IReadOnlyList<Guid> RoleIds,
    string RowVersion);

public sealed record RoleDto(
    Guid Id,
    Guid? TenantId,
    string Code,
    string Name,
    bool IsSystem,
    IReadOnlyList<string> Permissions,
    string RowVersion);

public sealed record CreateRoleRequest(
    string Code,
    string Name,
    IReadOnlyList<string> Permissions);

public sealed record UpdateRoleRequest(
    string Name,
    IReadOnlyList<string> Permissions,
    string RowVersion);

public sealed record PermissionCatalogDto(
    string Code,
    string ModuleCode,
    string Description);

public interface IAuthService
{
    Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken ct = default);
    Task<LoginResponse> RefreshAsync(RefreshTokenRequest request, CancellationToken ct = default);
    Task LogoutAsync(RefreshTokenRequest request, CancellationToken ct = default);
    Task<MeResponse> GetMeAsync(Guid userId, Guid? currentTenantId, CancellationToken ct = default);
}

public interface IIdentityAdminService
{
    Task<PagedResult<MemberDto>> ListMembersAsync(PagedQuery query, CancellationToken ct = default);
    Task<MemberDto> AddMemberAsync(AddMemberRequest request, CancellationToken ct = default);
    Task<MemberDto> UpdateMemberAsync(Guid membershipId, UpdateMemberRequest request, CancellationToken ct = default);
    Task RemoveMemberAsync(Guid membershipId, CancellationToken ct = default);

    Task<IReadOnlyList<RoleDto>> ListRolesAsync(CancellationToken ct = default);
    Task<RoleDto> CreateRoleAsync(CreateRoleRequest request, CancellationToken ct = default);
    Task<RoleDto> UpdateRoleAsync(Guid roleId, UpdateRoleRequest request, CancellationToken ct = default);
    Task DeleteRoleAsync(Guid roleId, CancellationToken ct = default);

    IReadOnlyList<PermissionCatalogDto> ListPermissions();
}

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string hash);
}

public interface IJwtTokenService
{
    (string Token, DateTime ExpiresAtUtc) GenerateAccessToken(User user);
    string GenerateRefreshToken();
    string HashToken(string rawToken);
}
