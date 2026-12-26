using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using MultiTenant.BuildingBlocks.Application;
using MultiTenant.BuildingBlocks.Domain;
using MultiTenant.BuildingBlocks.Infrastructure.Persistence;
using MultiTenant.Modules.Tenancy.Application.Services;
using MultiTenant.Modules.Tenancy.Contracts;
using MultiTenant.Modules.Tenancy.Domain.Entities;
using MultiTenant.Modules.Tenancy.Infrastructure.Persistence;

namespace MultiTenant.Modules.Tenancy.Infrastructure.Services;

public sealed class TenancyService(
    TenancyDbContext db,
    ITenantContext tenantContext,
    IDistributedCache cache)
    : ITenancyAdminService, ITenantQueryService
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);

    public async Task<PagedResult<TenantDto>> ListTenantsAsync(PagedQuery query, CancellationToken ct = default)
    {
        using var _ = tenantContext.BeginSystemBypass();

        var q = db.Tenants.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            q = q.Where(x => x.Code.Contains(term) || x.Name.Contains(term));
        }

        q = query.Sort?.Trim() switch
        {
            "name" => q.OrderBy(x => x.Name),
            "-name" => q.OrderByDescending(x => x.Name),
            "code" => q.OrderBy(x => x.Code),
            "-code" => q.OrderByDescending(x => x.Code),
            "createdAtUtc" => q.OrderBy(x => x.CreatedAtUtc),
            _ => q.OrderByDescending(x => x.CreatedAtUtc)
        };

        var projected = q.Select(x => new TenantDto(
            x.Id,
            x.Code,
            x.Name,
            x.Status.ToString(),
            x.DefaultLocale,
            x.ThemeConfigJson,
            x.CreatedAtUtc,
            Convert.ToBase64String(x.RowVersion)));

        return await projected.ToPagedResultAsync(query, ct);
    }

    public async Task<TenantDto> GetTenantAsync(Guid id, CancellationToken ct = default)
    {
        using var _ = tenantContext.BeginSystemBypass();
        var t = await db.Tenants.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new NotFoundException("tenancy.tenant_not_found", $"Tenant '{id}' was not found.");

        return MapTenant(t);
    }

    public async Task<TenantDto> CreateTenantAsync(CreateTenantRequest request, CancellationToken ct = default)
    {
        using var _ = tenantContext.BeginSystemBypass();

        var normalizedCode = request.Code.Trim().ToLowerInvariant();
        if (await db.Tenants.AnyAsync(x => x.Code == normalizedCode, ct))
            throw new ConflictException("tenancy.duplicate_code", $"Tenant code '{normalizedCode}' already exists.");

        var tenant = new Tenant(normalizedCode, request.Name, request.DefaultLocale, request.ThemeConfigJson);
        db.Tenants.Add(tenant);

        if (!string.IsNullOrWhiteSpace(request.PrimaryDomain))
        {
            var normalizedDomain = TenantDomain.NormalizeDomain(request.PrimaryDomain);
            if (await db.TenantDomains.AnyAsync(x => x.Domain == normalizedDomain, ct))
                throw new ConflictException("tenancy.duplicate_domain", $"Domain '{normalizedDomain}' is already assigned.");

            db.TenantDomains.Add(new TenantDomain(tenant.Id, normalizedDomain, isPrimary: true, isVerified: true));
        }

        var coreModules = await db.ModuleDefinitions.AsNoTracking()
            .Where(m => m.IsCore)
            .Select(m => m.Code)
            .ToListAsync(ct);

        foreach (var moduleCode in coreModules)
        {
            db.TenantModules.Add(new TenantModule(tenant.Id, moduleCode, isEnabled: true));
        }

        await db.SaveChangesAsync(ct);
        return MapTenant(tenant);
    }

    public async Task<TenantDto> UpdateTenantAsync(Guid id, UpdateTenantRequest request, CancellationToken ct = default)
    {
        using var _ = tenantContext.BeginSystemBypass();

        var tenant = await db.Tenants.FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new NotFoundException("tenancy.tenant_not_found", $"Tenant '{id}' was not found.");

        byte[] expectedRowVersion;
        try
        {
            expectedRowVersion = Convert.FromBase64String(request.RowVersion);
        }
        catch (FormatException)
        {
            throw new DomainException("common.invalid_row_version", "Invalid RowVersion format.");
        }

        db.Entry(tenant).Property(x => x.RowVersion).OriginalValue = expectedRowVersion;
        tenant.Update(request.Name, request.Status, request.DefaultLocale, request.ThemeConfigJson);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException("common.concurrency_conflict", "The tenant was modified by another user.");
        }

        await InvalidateTenantCacheAsync(id, ct);
        return MapTenant(tenant);
    }

    public async Task DeleteTenantAsync(Guid id, CancellationToken ct = default)
    {
        using var _ = tenantContext.BeginSystemBypass();

        var tenant = await db.Tenants.FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new NotFoundException("tenancy.tenant_not_found", $"Tenant '{id}' was not found.");

        db.Tenants.Remove(tenant);
        await db.SaveChangesAsync(ct);
        await InvalidateTenantCacheAsync(id, ct);
    }

    public async Task<IReadOnlyList<TenantDomainDto>> ListDomainsAsync(Guid tenantId, CancellationToken ct = default)
    {
        using var _ = tenantContext.BeginSystemBypass();
        await EnsureTenantExistsAsync(tenantId, ct);

        return await db.TenantDomains.AsNoTracking()
            .Where(x => x.TenantId == tenantId)
            .OrderByDescending(x => x.IsPrimary)
            .ThenBy(x => x.Domain)
            .Select(x => new TenantDomainDto(x.Id, x.TenantId, x.Domain, x.IsPrimary, x.IsVerified, x.CreatedAtUtc))
            .ToListAsync(ct);
    }

    public async Task<TenantDomainDto> AddDomainAsync(Guid tenantId, AddTenantDomainRequest request, CancellationToken ct = default)
    {
        using var _ = tenantContext.BeginSystemBypass();
        await EnsureTenantExistsAsync(tenantId, ct);

        var normalized = TenantDomain.NormalizeDomain(request.Domain);
        if (await db.TenantDomains.AnyAsync(x => x.Domain == normalized, ct))
            throw new ConflictException("tenancy.duplicate_domain", $"Domain '{normalized}' is already assigned.");

        if (request.IsPrimary)
        {
            var existingPrimaries = await db.TenantDomains
                .Where(x => x.TenantId == tenantId && x.IsPrimary)
                .ToListAsync(ct);
            foreach (var p in existingPrimaries)
                p.SetPrimary(false);
        }

        var entity = new TenantDomain(tenantId, normalized, request.IsPrimary, isVerified: true);
        db.TenantDomains.Add(entity);
        await db.SaveChangesAsync(ct);
        await cache.RemoveAsync(HostCacheKey(normalized), ct);

        return new TenantDomainDto(entity.Id, entity.TenantId, entity.Domain, entity.IsPrimary, entity.IsVerified, entity.CreatedAtUtc);
    }

    public async Task RemoveDomainAsync(Guid tenantId, Guid domainId, CancellationToken ct = default)
    {
        using var _ = tenantContext.BeginSystemBypass();
        var entity = await db.TenantDomains.FirstOrDefaultAsync(x => x.Id == domainId && x.TenantId == tenantId, ct)
            ?? throw new NotFoundException("tenancy.domain_not_found", $"Domain '{domainId}' was not found.");

        db.TenantDomains.Remove(entity);
        await db.SaveChangesAsync(ct);
        await cache.RemoveAsync(HostCacheKey(entity.Domain), ct);
    }

    public async Task<IReadOnlyList<ModuleCatalogDto>> ListModuleCatalogAsync(CancellationToken ct = default)
    {
        using var _ = tenantContext.BeginSystemBypass();
        var defs = await db.ModuleDefinitions.AsNoTracking()
            .OrderByDescending(x => x.IsCore)
            .ThenBy(x => x.Category)
            .ThenBy(x => x.Name)
            .ToListAsync(ct);

        return defs.Select(x => new ModuleCatalogDto(
            x.Code,
            x.Name,
            x.Category,
            x.IsCore,
            ParseDependsOn(x.DependsOnJson))).ToList();
    }

    public async Task<IReadOnlyList<TenantModuleStateDto>> ListTenantModulesAsync(Guid tenantId, CancellationToken ct = default)
    {
        using var _ = tenantContext.BeginSystemBypass();
        await EnsureTenantExistsAsync(tenantId, ct);

        var defs = await db.ModuleDefinitions.AsNoTracking()
            .OrderByDescending(x => x.IsCore)
            .ThenBy(x => x.Category)
            .ThenBy(x => x.Name)
            .ToListAsync(ct);

        var states = await db.TenantModules.AsNoTracking()
            .Where(x => x.TenantId == tenantId)
            .ToDictionaryAsync(x => x.ModuleCode, ct);

        return defs.Select(d =>
        {
            states.TryGetValue(d.Code, out var tm);
            var enabled = d.IsCore || (tm?.IsEnabled ?? false);
            return new TenantModuleStateDto(
                d.Code,
                d.Name,
                d.Category,
                d.IsCore,
                enabled,
                ParseDependsOn(d.DependsOnJson),
                tm?.ConfigJson,
                tm?.EnabledAtUtc);
        }).ToList();
    }

    public async Task<TenantModuleStateDto> ToggleTenantModuleAsync(
        Guid tenantId,
        string moduleCode,
        ToggleTenantModuleRequest request,
        CancellationToken ct = default)
    {
        using var _ = tenantContext.BeginSystemBypass();
        await EnsureTenantExistsAsync(tenantId, ct);

        var code = moduleCode.Trim().ToLowerInvariant();
        var def = await db.ModuleDefinitions.AsNoTracking().FirstOrDefaultAsync(x => x.Code == code, ct)
            ?? throw new NotFoundException("tenancy.module_not_found", $"Module '{code}' does not exist.");

        if (def.IsCore && !request.IsEnabled)
            throw new DomainException("tenancy.core_module_required", $"Core module '{code}' cannot be disabled.");

        var allDefs = await db.ModuleDefinitions.AsNoTracking().ToListAsync(ct);
        var currentStates = await db.TenantModules
            .Where(x => x.TenantId == tenantId)
            .ToDictionaryAsync(x => x.ModuleCode, ct);

        bool IsModuleCurrentlyEnabled(string mCode)
        {
            var mDef = allDefs.FirstOrDefault(x => x.Code == mCode);
            if (mDef is { IsCore: true }) return true;
            return currentStates.TryGetValue(mCode, out var tm) && tm.IsEnabled;
        }

        if (request.IsEnabled)
        {
            var deps = ParseDependsOn(def.DependsOnJson);
            var missing = deps.Where(dep => !IsModuleCurrentlyEnabled(dep)).ToList();
            if (missing.Count > 0)
            {
                throw new DomainException(
                    "tenancy.module_dependency_missing",
                    $"Cannot enable '{code}'. Required modules must be enabled first: {string.Join(", ", missing)}.");
            }
        }
        else
        {
            var dependents = allDefs
                .Where(other => other.Code != code && IsModuleCurrentlyEnabled(other.Code) && ParseDependsOn(other.DependsOnJson).Contains(code))
                .Select(other => other.Code)
                .ToList();

            if (dependents.Count > 0)
            {
                throw new DomainException(
                    "tenancy.module_has_dependents",
                    $"Cannot disable '{code}' because enabled modules depend on it: {string.Join(", ", dependents)}.");
            }
        }

        if (currentStates.TryGetValue(code, out var existing))
        {
            existing.SetEnabled(request.IsEnabled, request.ConfigJson);
        }
        else
        {
            existing = new TenantModule(tenantId, code, request.IsEnabled, request.ConfigJson);
            db.TenantModules.Add(existing);
        }

        await db.SaveChangesAsync(ct);
        await cache.RemoveAsync(ModuleCacheKey(tenantId, code), ct);
        await InvalidateTenantCacheAsync(tenantId, ct);

        return new TenantModuleStateDto(
            def.Code,
            def.Name,
            def.Category,
            def.IsCore,
            existing.IsEnabled,
            ParseDependsOn(def.DependsOnJson),
            existing.ConfigJson,
            existing.EnabledAtUtc);
    }

    public async Task<TenantSummaryDto?> GetByIdAsync(Guid tenantId, CancellationToken ct = default)
    {
        using var _ = tenantContext.BeginSystemBypass();
        return await db.Tenants.AsNoTracking()
            .Where(x => x.Id == tenantId)
            .Select(x => new TenantSummaryDto(x.Id, x.Code, x.Name, x.Status.ToString(), x.DefaultLocale))
            .FirstOrDefaultAsync(ct);
    }

    public async Task<IReadOnlyList<TenantSummaryDto>> GetByIdsAsync(IReadOnlyCollection<Guid> tenantIds, CancellationToken ct = default)
    {
        if (tenantIds.Count == 0) return [];
        using var _ = tenantContext.BeginSystemBypass();
        return await db.Tenants.AsNoTracking()
            .Where(x => tenantIds.Contains(x.Id))
            .OrderBy(x => x.Name)
            .Select(x => new TenantSummaryDto(x.Id, x.Code, x.Name, x.Status.ToString(), x.DefaultLocale))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<TenantSummaryDto>> GetAllActiveAsync(CancellationToken ct = default)
    {
        using var _ = tenantContext.BeginSystemBypass();
        return await db.Tenants.AsNoTracking()
            .Where(x => x.Status == TenantStatus.Active)
            .OrderBy(x => x.Name)
            .Select(x => new TenantSummaryDto(x.Id, x.Code, x.Name, x.Status.ToString(), x.DefaultLocale))
            .ToListAsync(ct);
    }

    public async Task<PublicSiteContextDto?> GetPublicSiteContextByHostAsync(string host, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(host)) return null;
        var normalizedHost = TenantDomain.NormalizeDomain(host);
        var cacheKey = HostCacheKey(normalizedHost);

        var cached = await cache.GetStringAsync(cacheKey, ct);
        if (!string.IsNullOrEmpty(cached))
        {
            return JsonSerializer.Deserialize<PublicSiteContextDto>(cached);
        }

        using var _ = tenantContext.BeginSystemBypass();
        var domain = await db.TenantDomains.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Domain == normalizedHost, ct);

        if (domain is null) return null;

        var tenant = await db.Tenants.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == domain.TenantId, ct);

        if (tenant is null) return null;

        var coreCodes = await db.ModuleDefinitions.AsNoTracking()
            .Where(x => x.IsCore)
            .Select(x => x.Code)
            .ToListAsync(ct);

        var enabledCodes = await db.TenantModules.AsNoTracking()
            .Where(x => x.TenantId == tenant.Id && x.IsEnabled)
            .Select(x => x.ModuleCode)
            .ToListAsync(ct);

        var allEnabled = coreCodes.Union(enabledCodes).Distinct().OrderBy(x => x).ToList();

        var result = new PublicSiteContextDto(
            tenant.Id,
            tenant.Code,
            tenant.Name,
            tenant.DefaultLocale,
            tenant.Status.ToString(),
            allEnabled);

        await cache.SetStringAsync(
            cacheKey,
            JsonSerializer.Serialize(result),
            new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = CacheDuration },
            ct);

        return result;
    }

    public async Task<bool> IsModuleEnabledAsync(Guid tenantId, string moduleCode, CancellationToken ct = default)
    {
        var code = moduleCode.Trim().ToLowerInvariant();
        var cacheKey = ModuleCacheKey(tenantId, code);
        var cached = await cache.GetStringAsync(cacheKey, ct);
        if (cached is "1" or "0")
            return cached == "1";

        using var _ = tenantContext.BeginSystemBypass();
        var isCore = await db.ModuleDefinitions.AsNoTracking()
            .AnyAsync(x => x.Code == code && x.IsCore, ct);

        var enabled = isCore || await db.TenantModules.AsNoTracking()
            .AnyAsync(x => x.TenantId == tenantId && x.ModuleCode == code && x.IsEnabled, ct);

        await cache.SetStringAsync(
            cacheKey,
            enabled ? "1" : "0",
            new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = CacheDuration },
            ct);

        return enabled;
    }

    private async Task EnsureTenantExistsAsync(Guid tenantId, CancellationToken ct)
    {
        if (!await db.Tenants.AnyAsync(x => x.Id == tenantId, ct))
            throw new NotFoundException("tenancy.tenant_not_found", $"Tenant '{tenantId}' was not found.");
    }

    private async Task InvalidateTenantCacheAsync(Guid tenantId, CancellationToken ct)
    {
        var domains = await db.TenantDomains.AsNoTracking()
            .Where(x => x.TenantId == tenantId)
            .Select(x => x.Domain)
            .ToListAsync(ct);

        foreach (var d in domains)
            await cache.RemoveAsync(HostCacheKey(d), ct);
    }

    private static string HostCacheKey(string normalizedHost) => $"tenancy:host:{normalizedHost}";
    private static string ModuleCacheKey(Guid tenantId, string code) => $"tenancy:mod:{tenantId:N}:{code}";

    private static IReadOnlyList<string> ParseDependsOn(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<List<string>>(json) ?? [];
        }
        catch
        {
            return [];
        }
    }

    private static TenantDto MapTenant(Tenant t) => new(
        t.Id,
        t.Code,
        t.Name,
        t.Status.ToString(),
        t.DefaultLocale,
        t.ThemeConfigJson,
        t.CreatedAtUtc,
        Convert.ToBase64String(t.RowVersion));
}
