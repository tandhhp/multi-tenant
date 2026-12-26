using MultiTenant.BuildingBlocks.Domain;

namespace MultiTenant.Modules.Identity.Domain.Entities;

public enum MembershipStatus
{
    Active = 1,
    Invited = 2,
    Suspended = 3
}

public sealed class TenantMembership : Entity, ITenantEntity
{
    public Guid TenantId { get; private set; }
    public Guid UserId { get; private set; }
    public MembershipStatus Status { get; private set; } = MembershipStatus.Active;

    private TenantMembership() { }

    public TenantMembership(Guid tenantId, Guid userId, MembershipStatus status = MembershipStatus.Active)
    {
        if (tenantId == Guid.Empty) throw new DomainException("identity.invalid_tenant", "TenantId is required.");
        if (userId == Guid.Empty) throw new DomainException("identity.invalid_user", "UserId is required.");

        TenantId = tenantId;
        UserId = userId;
        Status = status;
    }

    public void SetStatus(MembershipStatus status) => Status = status;
}

public sealed class Role : Entity
{
    public Guid? TenantId { get; private set; }
    public string Code { get; private set; } = default!;
    public string Name { get; private set; } = default!;
    public bool IsSystem { get; private set; }

    private Role() { }

    public Role(Guid? tenantId, string code, string name, bool isSystem = false)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new DomainException("identity.invalid_role_code", "Role code is required.");
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("identity.invalid_role_name", "Role name is required.");

        TenantId = tenantId;
        Code = code.Trim().ToLowerInvariant();
        Name = name.Trim();
        IsSystem = isSystem;
    }

    public void Update(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("identity.invalid_role_name", "Role name is required.");
        Name = name.Trim();
    }
}

public sealed class RolePermission : Entity
{
    public Guid RoleId { get; private set; }
    public string PermissionCode { get; private set; } = default!;

    private RolePermission() { }

    public RolePermission(Guid roleId, string permissionCode)
    {
        RoleId = roleId;
        PermissionCode = permissionCode.Trim().ToLowerInvariant();
    }
}

public sealed class MemberRole : Entity, ITenantEntity
{
    public Guid TenantId { get; private set; }
    public Guid MembershipId { get; private set; }
    public Guid RoleId { get; private set; }

    private MemberRole() { }

    public MemberRole(Guid tenantId, Guid membershipId, Guid roleId)
    {
        TenantId = tenantId;
        MembershipId = membershipId;
        RoleId = roleId;
    }
}
