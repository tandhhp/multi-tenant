namespace MultiTenant.BuildingBlocks.Application;

public interface ITenantContext
{
    Guid? TenantId { get; }
    string? TenantCode { get; }
    bool IsSystemBypass { get; }

    void SetTenant(Guid tenantId, string? tenantCode = null);
    void Clear();
    IDisposable BeginSystemBypass();
}
