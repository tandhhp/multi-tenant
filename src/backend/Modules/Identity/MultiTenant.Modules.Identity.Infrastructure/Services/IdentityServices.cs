using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MultiTenant.BuildingBlocks.Application;
using MultiTenant.BuildingBlocks.Domain;
using MultiTenant.BuildingBlocks.Infrastructure.Persistence;
using MultiTenant.Modules.Identity.Application.Services;
using MultiTenant.Modules.Identity.Contracts;
using MultiTenant.Modules.Identity.Domain.Entities;
using MultiTenant.Modules.Identity.Infrastructure.Persistence;
using MultiTenant.Modules.Tenancy.Contracts;

namespace MultiTenant.Modules.Identity.Infrastructure.Services;

public sealed class IdentityServices(
    IdentityDbContext db,
    ITenantContext tenantContext,
    ITenantQueryService tenantQuery,
    IPasswordHasher passwordHasher,
    IJwtTokenService jwtTokenService,
    IOptions<JwtOptions> jwtOptions)
    : IAuthService, IIdentityAdminService, ITenantAccessService
{
    public async Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        using var _ = tenantContext.BeginSystemBypass();

        var email = User.NormalizeEmail(request.Email);
        var user = await db.Users.FirstOrDefaultAsync(x => x.Email == email, ct);
        if (user is null || !user.IsActive || !passwordHasher.Verify(request.Password, user.PasswordHash))
            throw new DomainException("identity.invalid_credentials", "Invalid email or password.", 401);

        user.RecordLogin(DateTime.UtcNow);

        var (accessToken, expiresAt) = jwtTokenService.GenerateAccessToken(user);
        var rawRefresh = jwtTokenService.GenerateRefreshToken();
        var refreshHash = jwtTokenService.HashToken(rawRefresh);
        var refreshEntity = new RefreshToken(user.Id, refreshHash, DateTime.UtcNow.AddDays(jwtOptions.Value.RefreshTokenDays));
        db.RefreshTokens.Add(refreshEntity);
        await db.SaveChangesAsync(ct);

        var tenants = await GetAccessibleTenantsAsync(user, ct);

        return new LoginResponse(
            accessToken,
            rawRefresh,
            expiresAt,
            new UserProfileDto(user.Id, user.Email, user.FullName, user.IsSuperAdmin),
            tenants);
    }

    public async Task<LoginResponse> RefreshAsync(RefreshTokenRequest request, CancellationToken ct = default)
    {
        using var _ = tenantContext.BeginSystemBypass();

        var hash = jwtTokenService.HashToken(request.RefreshToken);
        var existing = await db.RefreshTokens.FirstOrDefaultAsync(x => x.TokenHash == hash, ct);
        if (existing is null || !existing.IsActive(DateTime.UtcNow))
            throw new DomainException("identity.invalid_refresh_token", "Refresh token is invalid or expired.", 401);

        var user = await db.Users.FirstOrDefaultAsync(x => x.Id == existing.UserId, ct);
        if (user is null || !user.IsActive)
            throw new DomainException("identity.user_inactive", "User account is inactive.", 401);

        existing.Revoke(DateTime.UtcNow);

        var (accessToken, expiresAt) = jwtTokenService.GenerateAccessToken(user);
        var newRawRefresh = jwtTokenService.GenerateRefreshToken();
        db.RefreshTokens.Add(new RefreshToken(user.Id, jwtTokenService.HashToken(newRawRefresh), DateTime.UtcNow.AddDays(jwtOptions.Value.RefreshTokenDays)));
        await db.SaveChangesAsync(ct);

        var tenants = await GetAccessibleTenantsAsync(user, ct);

        return new LoginResponse(
            accessToken,
            newRawRefresh,
            expiresAt,
            new UserProfileDto(user.Id, user.Email, user.FullName, user.IsSuperAdmin),
            tenants);
    }

    public async Task LogoutAsync(RefreshTokenRequest request, CancellationToken ct = default)
    {
        using var _ = tenantContext.BeginSystemBypass();
        var hash = jwtTokenService.HashToken(request.RefreshToken);
        var existing = await db.RefreshTokens.FirstOrDefaultAsync(x => x.TokenHash == hash, ct);
        if (existing is not null && existing.RevokedAtUtc is null)
        {
            existing.Revoke(DateTime.UtcNow);
            await db.SaveChangesAsync(ct);
        }
    }

    public async Task<MeResponse> GetMeAsync(Guid userId, Guid? currentTenantId, CancellationToken ct = default)
    {
        using var _ = tenantContext.BeginSystemBypass();
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(x => x.Id == userId, ct)
            ?? throw new NotFoundException("identity.user_not_found", "User not found.");

        var tenants = await GetAccessibleTenantsAsync(user, ct);
        var permissions = new List<string>();

        if (user.IsSuperAdmin)
        {
            permissions.AddRange(IdentityPermissions.All.Select(p => p.Code));
        }
        else if (currentTenantId.HasValue)
        {
            var access = await CheckAccessAsync(userId, currentTenantId.Value, ct);
            if (access.HasAccess)
                permissions.AddRange(access.Permissions);
        }

        return new MeResponse(
            new UserProfileDto(user.Id, user.Email, user.FullName, user.IsSuperAdmin),
            currentTenantId,
            tenants,
            permissions.Distinct().OrderBy(x => x).ToList());
    }

    public async Task<TenantAccessResult> CheckAccessAsync(Guid userId, Guid tenantId, CancellationToken ct = default)
    {
        using var _ = tenantContext.BeginSystemBypass();

        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(x => x.Id == userId && x.IsActive, ct);
        if (user is null)
            return new TenantAccessResult(false, new HashSet<string>());

        if (user.IsSuperAdmin)
            return new TenantAccessResult(true, IdentityPermissions.All.Select(p => p.Code).ToHashSet());

        var membership = await db.TenantMemberships.AsNoTracking()
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.UserId == userId && x.Status == MembershipStatus.Active, ct);

        if (membership is null)
            return new TenantAccessResult(false, new HashSet<string>());

        var roleIds = await db.MemberRoles.AsNoTracking()
            .Where(mr => mr.TenantId == tenantId && mr.MembershipId == membership.Id)
            .Select(mr => mr.RoleId)
            .ToListAsync(ct);

        var perms = await db.RolePermissions.AsNoTracking()
            .Where(rp => roleIds.Contains(rp.RoleId))
            .Select(rp => rp.PermissionCode)
            .Distinct()
            .ToListAsync(ct);

        return new TenantAccessResult(true, perms.ToHashSet(StringComparer.OrdinalIgnoreCase));
    }

    public async Task<PagedResult<MemberDto>> ListMembersAsync(PagedQuery query, CancellationToken ct = default)
    {
        var tenantId = RequireTenantId();

        var q = from m in db.TenantMemberships.AsNoTracking()
                join u in db.Users.AsNoTracking() on m.UserId equals u.Id
                where m.TenantId == tenantId
                select new { m, u };

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            q = q.Where(x => x.u.Email.Contains(term) || x.u.FullName.Contains(term));
        }

        q = query.Sort?.Trim() switch
        {
            "email" => q.OrderBy(x => x.u.Email),
            "-email" => q.OrderByDescending(x => x.u.Email),
            "fullName" => q.OrderBy(x => x.u.FullName),
            _ => q.OrderByDescending(x => x.m.CreatedAtUtc)
        };

        var pageResult = await q.ToPagedResultAsync(query, ct);
        var membershipIds = pageResult.Items.Select(x => x.m.Id).ToList();

        var memberRoles = await (from mr in db.MemberRoles.AsNoTracking()
                                 join r in db.Roles.AsNoTracking() on mr.RoleId equals r.Id
                                 where membershipIds.Contains(mr.MembershipId)
                                 select new { mr.MembershipId, Role = new RoleSummaryDto(r.Id, r.Code, r.Name) })
            .ToListAsync(ct);

        var roleLookup = memberRoles.ToLookup(x => x.MembershipId, x => x.Role);

        var items = pageResult.Items.Select(x => new MemberDto(
            x.m.Id,
            x.u.Id,
            x.u.Email,
            x.u.FullName,
            x.m.Status.ToString(),
            roleLookup[x.m.Id].ToList(),
            x.m.CreatedAtUtc,
            Convert.ToBase64String(x.m.RowVersion))).ToList();

        return new PagedResult<MemberDto>(items, pageResult.Page, pageResult.PageSize, pageResult.TotalCount);
    }

    public async Task<MemberDto> AddMemberAsync(AddMemberRequest request, CancellationToken ct = default)
    {
        var tenantId = RequireTenantId();
        var email = User.NormalizeEmail(request.Email);

        var user = await db.Users.FirstOrDefaultAsync(x => x.Email == email, ct);
        if (user is null)
        {
            var pwd = string.IsNullOrWhiteSpace(request.InitialPassword) ? "TempPass@123!" : request.InitialPassword;
            user = new User(email, passwordHasher.Hash(pwd), request.FullName, isSuperAdmin: false);
            db.Users.Add(user);
        }

        var existingMembership = await db.TenantMemberships
            .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.UserId == user.Id, ct);

        if (existingMembership is not null)
            throw new ConflictException("identity.member_exists", $"User '{email}' is already a member of this website.");

        var membership = new TenantMembership(tenantId, user.Id, MembershipStatus.Active);
        db.TenantMemberships.Add(membership);

        var validRoleIds = await db.Roles.AsNoTracking()
            .Where(r => request.RoleIds.Contains(r.Id))
            .Select(r => new RoleSummaryDto(r.Id, r.Code, r.Name))
            .ToListAsync(ct);

        foreach (var role in validRoleIds)
        {
            db.MemberRoles.Add(new MemberRole(tenantId, membership.Id, role.Id));
        }

        await db.SaveChangesAsync(ct);

        return new MemberDto(
            membership.Id,
            user.Id,
            user.Email,
            user.FullName,
            membership.Status.ToString(),
            validRoleIds,
            membership.CreatedAtUtc,
            Convert.ToBase64String(membership.RowVersion));
    }

    public async Task<MemberDto> UpdateMemberAsync(Guid membershipId, UpdateMemberRequest request, CancellationToken ct = default)
    {
        var tenantId = RequireTenantId();

        var membership = await db.TenantMemberships
            .FirstOrDefaultAsync(x => x.Id == membershipId && x.TenantId == tenantId, ct)
            ?? throw new NotFoundException("identity.member_not_found", $"Membership '{membershipId}' was not found.");

        byte[] expectedRowVersion;
        try { expectedRowVersion = Convert.FromBase64String(request.RowVersion); }
        catch (FormatException) { throw new DomainException("common.invalid_row_version", "Invalid RowVersion format."); }

        db.Entry(membership).Property(x => x.RowVersion).OriginalValue = expectedRowVersion;
        membership.SetStatus(request.Status);

        var existingRoles = await db.MemberRoles
            .Where(x => x.TenantId == tenantId && x.MembershipId == membershipId)
            .ToListAsync(ct);

        db.MemberRoles.RemoveRange(existingRoles);

        var validRoles = await db.Roles.AsNoTracking()
            .Where(r => request.RoleIds.Contains(r.Id))
            .Select(r => new RoleSummaryDto(r.Id, r.Code, r.Name))
            .ToListAsync(ct);

        foreach (var role in validRoles)
        {
            db.MemberRoles.Add(new MemberRole(tenantId, membership.Id, role.Id));
        }

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException("common.concurrency_conflict", "The membership was modified by another user.");
        }

        var user = await db.Users.AsNoTracking().FirstAsync(x => x.Id == membership.UserId, ct);

        return new MemberDto(
            membership.Id,
            user.Id,
            user.Email,
            user.FullName,
            membership.Status.ToString(),
            validRoles,
            membership.CreatedAtUtc,
            Convert.ToBase64String(membership.RowVersion));
    }

    public async Task RemoveMemberAsync(Guid membershipId, CancellationToken ct = default)
    {
        var tenantId = RequireTenantId();

        var membership = await db.TenantMemberships
            .FirstOrDefaultAsync(x => x.Id == membershipId && x.TenantId == tenantId, ct)
            ?? throw new NotFoundException("identity.member_not_found", $"Membership '{membershipId}' was not found.");

        var memberRoles = await db.MemberRoles
            .Where(x => x.TenantId == tenantId && x.MembershipId == membershipId)
            .ToListAsync(ct);

        db.MemberRoles.RemoveRange(memberRoles);
        db.TenantMemberships.Remove(membership);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<RoleDto>> ListRolesAsync(CancellationToken ct = default)
    {
        RequireTenantId();
        var roles = await db.Roles.AsNoTracking()
            .OrderByDescending(r => r.IsSystem)
            .ThenBy(r => r.Name)
            .ToListAsync(ct);

        var roleIds = roles.Select(r => r.Id).ToList();
        var perms = await db.RolePermissions.AsNoTracking()
            .Where(rp => roleIds.Contains(rp.RoleId))
            .ToListAsync(ct);

        var permLookup = perms.ToLookup(x => x.RoleId, x => x.PermissionCode);

        return roles.Select(r => new RoleDto(
            r.Id,
            r.TenantId,
            r.Code,
            r.Name,
            r.IsSystem,
            permLookup[r.Id].OrderBy(p => p).ToList(),
            Convert.ToBase64String(r.RowVersion))).ToList();
    }

    public async Task<RoleDto> CreateRoleAsync(CreateRoleRequest request, CancellationToken ct = default)
    {
        var tenantId = RequireTenantId();
        var code = request.Code.Trim().ToLowerInvariant();

        if (await db.Roles.AnyAsync(r => r.TenantId == tenantId && r.Code == code, ct))
            throw new ConflictException("identity.duplicate_role_code", $"Role code '{code}' already exists in this website.");

        var role = new Role(tenantId, code, request.Name, isSystem: false);
        db.Roles.Add(role);

        var validPerms = ValidatePermissions(request.Permissions);
        foreach (var p in validPerms)
            db.RolePermissions.Add(new RolePermission(role.Id, p));

        await db.SaveChangesAsync(ct);
        return new RoleDto(role.Id, role.TenantId, role.Code, role.Name, role.IsSystem, validPerms, Convert.ToBase64String(role.RowVersion));
    }

    public async Task<RoleDto> UpdateRoleAsync(Guid roleId, UpdateRoleRequest request, CancellationToken ct = default)
    {
        var tenantId = RequireTenantId();
        var role = await db.Roles.FirstOrDefaultAsync(r => r.Id == roleId && r.TenantId == tenantId, ct)
            ?? throw new NotFoundException("identity.role_not_found", $"Role '{roleId}' was not found for this website.");

        if (role.IsSystem)
            throw new ForbiddenException("identity.system_role_immutable", "System roles cannot be modified.");

        byte[] expectedRowVersion;
        try { expectedRowVersion = Convert.FromBase64String(request.RowVersion); }
        catch (FormatException) { throw new DomainException("common.invalid_row_version", "Invalid RowVersion format."); }

        db.Entry(role).Property(x => x.RowVersion).OriginalValue = expectedRowVersion;
        role.Update(request.Name);

        var existingPerms = await db.RolePermissions.Where(rp => rp.RoleId == roleId).ToListAsync(ct);
        db.RolePermissions.RemoveRange(existingPerms);

        var validPerms = ValidatePermissions(request.Permissions);
        foreach (var p in validPerms)
            db.RolePermissions.Add(new RolePermission(role.Id, p));

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException("common.concurrency_conflict", "The role was modified by another user.");
        }

        return new RoleDto(role.Id, role.TenantId, role.Code, role.Name, role.IsSystem, validPerms, Convert.ToBase64String(role.RowVersion));
    }

    public async Task DeleteRoleAsync(Guid roleId, CancellationToken ct = default)
    {
        var tenantId = RequireTenantId();
        var role = await db.Roles.FirstOrDefaultAsync(r => r.Id == roleId && r.TenantId == tenantId, ct)
            ?? throw new NotFoundException("identity.role_not_found", $"Role '{roleId}' was not found for this website.");

        if (role.IsSystem)
            throw new ForbiddenException("identity.system_role_immutable", "System roles cannot be deleted.");

        var perms = await db.RolePermissions.Where(rp => rp.RoleId == roleId).ToListAsync(ct);
        var memberRoles = await db.MemberRoles.Where(mr => mr.RoleId == roleId).ToListAsync(ct);

        db.RolePermissions.RemoveRange(perms);
        db.MemberRoles.RemoveRange(memberRoles);
        db.Roles.Remove(role);
        await db.SaveChangesAsync(ct);
    }

    public IReadOnlyList<PermissionCatalogDto> ListPermissions()
    {
        return IdentityPermissions.All
            .Select(p => new PermissionCatalogDto(p.Code, p.ModuleCode, p.Description))
            .ToList();
    }

    private Guid RequireTenantId()
    {
        return tenantContext.TenantId
            ?? throw new DomainException("tenancy.tenant_required", "X-Tenant-Id header is required for this operation.", 400);
    }

    private async Task<IReadOnlyList<AccessibleTenantDto>> GetAccessibleTenantsAsync(User user, CancellationToken ct)
    {
        if (user.IsSuperAdmin)
        {
            var all = await tenantQuery.GetAllActiveAsync(ct);
            return all.Select(t => new AccessibleTenantDto(t.Id, t.Code, t.Name, t.DefaultLocale)).ToList();
        }

        var tenantIds = await db.TenantMemberships.AsNoTracking()
            .Where(m => m.UserId == user.Id && m.Status == MembershipStatus.Active)
            .Select(m => m.TenantId)
            .Distinct()
            .ToListAsync(ct);

        var summaries = await tenantQuery.GetByIdsAsync(tenantIds, ct);
        return summaries
            .Where(t => t.Status == "Active")
            .Select(t => new AccessibleTenantDto(t.Id, t.Code, t.Name, t.DefaultLocale))
            .ToList();
    }

    private static List<string> ValidatePermissions(IReadOnlyList<string> permissions)
    {
        var allowed = IdentityPermissions.All.Select(p => p.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var normalized = permissions
            .Select(p => p.Trim().ToLowerInvariant())
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Distinct()
            .ToList();

        var invalid = normalized.Where(p => !allowed.Contains(p)).ToList();
        if (invalid.Count > 0)
            throw new DomainException("identity.invalid_permissions", $"Unknown permission(s): {string.Join(", ", invalid)}");

        return normalized;
    }
}
