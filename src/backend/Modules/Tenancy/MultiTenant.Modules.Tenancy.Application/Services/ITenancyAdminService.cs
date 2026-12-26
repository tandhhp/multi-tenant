using MultiTenant.BuildingBlocks.Application;
using MultiTenant.Modules.Tenancy.Domain.Entities;

namespace MultiTenant.Modules.Tenancy.Application.Services;

public sealed record TenantDto(
    Guid Id,
    string Code,
    string Name,
    string Status,
    string DefaultLocale,
    string? ThemeConfigJson,
    DateTime CreatedAtUtc,
    string RowVersion);

public sealed record CreateTenantRequest(
    string Code,
    string Name,
    string DefaultLocale = "vi-VN",
    string? PrimaryDomain = null,
    string? ThemeConfigJson = null);

public sealed record UpdateTenantRequest(
    string Name,
    TenantStatus Status,
    string DefaultLocale,
    string? ThemeConfigJson,
    string RowVersion);

public sealed record TenantDomainDto(
    Guid Id,
    Guid TenantId,
    string Domain,
    bool IsPrimary,
    bool IsVerified,
    DateTime CreatedAtUtc);

public sealed record AddTenantDomainRequest(
    string Domain,
    bool IsPrimary = false);

public sealed record ModuleCatalogDto(
    string Code,
    string Name,
    string Category,
    bool IsCore,
    IReadOnlyList<string> DependsOn);

public sealed record TenantModuleStateDto(
    string ModuleCode,
    string Name,
    string Category,
    bool IsCore,
    bool IsEnabled,
    IReadOnlyList<string> DependsOn,
    string? ConfigJson,
    DateTime? EnabledAtUtc);

public sealed record ToggleTenantModuleRequest(
    bool IsEnabled,
    string? ConfigJson = null);

public interface ITenancyAdminService
{
    Task<PagedResult<TenantDto>> ListTenantsAsync(PagedQuery query, CancellationToken ct = default);
    Task<TenantDto> GetTenantAsync(Guid id, CancellationToken ct = default);
    Task<TenantDto> CreateTenantAsync(CreateTenantRequest request, CancellationToken ct = default);
    Task<TenantDto> UpdateTenantAsync(Guid id, UpdateTenantRequest request, CancellationToken ct = default);
    Task DeleteTenantAsync(Guid id, CancellationToken ct = default);

    Task<IReadOnlyList<TenantDomainDto>> ListDomainsAsync(Guid tenantId, CancellationToken ct = default);
    Task<TenantDomainDto> AddDomainAsync(Guid tenantId, AddTenantDomainRequest request, CancellationToken ct = default);
    Task RemoveDomainAsync(Guid tenantId, Guid domainId, CancellationToken ct = default);

    Task<IReadOnlyList<ModuleCatalogDto>> ListModuleCatalogAsync(CancellationToken ct = default);
    Task<IReadOnlyList<TenantModuleStateDto>> ListTenantModulesAsync(Guid tenantId, CancellationToken ct = default);
    Task<TenantModuleStateDto> ToggleTenantModuleAsync(Guid tenantId, string moduleCode, ToggleTenantModuleRequest request, CancellationToken ct = default);
}
