namespace MultiTenant.Modules.Tenancy.Contracts;

public static class TenancyPermissions
{
    public const string TenantRead = "tenancy.tenant.read";
    public const string TenantCreate = "tenancy.tenant.create";
    public const string TenantUpdate = "tenancy.tenant.update";
    public const string TenantDelete = "tenancy.tenant.delete";
    public const string DomainManage = "tenancy.domain.manage";
    public const string ModuleRead = "tenancy.module.read";
    public const string ModuleToggle = "tenancy.module.toggle";
}

public sealed record TenantSummaryDto(
    Guid Id,
    string Code,
    string Name,
    string Status,
    string DefaultLocale);

public sealed record PublicSiteContextDto(
    Guid TenantId,
    string Code,
    string Name,
    string DefaultLocale,
    string Status,
    IReadOnlyList<string> EnabledModules);

public interface ITenantQueryService
{
    Task<TenantSummaryDto?> GetByIdAsync(Guid tenantId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TenantSummaryDto>> GetByIdsAsync(IReadOnlyCollection<Guid> tenantIds, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TenantSummaryDto>> GetAllActiveAsync(CancellationToken cancellationToken = default);
    Task<PublicSiteContextDto?> GetPublicSiteContextByHostAsync(string host, CancellationToken cancellationToken = default);
    Task<bool> IsModuleEnabledAsync(Guid tenantId, string moduleCode, CancellationToken cancellationToken = default);
}
