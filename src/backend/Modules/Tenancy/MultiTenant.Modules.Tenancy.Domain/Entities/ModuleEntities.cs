using MultiTenant.BuildingBlocks.Domain;

namespace MultiTenant.Modules.Tenancy.Domain.Entities;

public sealed class ModuleDefinition : Entity
{
    public string Code { get; private set; } = default!;
    public string Name { get; private set; } = default!;
    public string Category { get; private set; } = default!;
    public bool IsCore { get; private set; }
    public string DependsOnJson { get; private set; } = "[]";

    private ModuleDefinition() { }

    public ModuleDefinition(string code, string name, string category, bool isCore, string dependsOnJson = "[]")
    {
        Code = code.Trim().ToLowerInvariant();
        Name = name.Trim();
        Category = category.Trim();
        IsCore = isCore;
        DependsOnJson = string.IsNullOrWhiteSpace(dependsOnJson) ? "[]" : dependsOnJson;
    }

    public void UpdateMetadata(string name, string category, bool isCore, string dependsOnJson)
    {
        Name = name.Trim();
        Category = category.Trim();
        IsCore = isCore;
        DependsOnJson = string.IsNullOrWhiteSpace(dependsOnJson) ? "[]" : dependsOnJson;
    }
}

public sealed class TenantModule : Entity, ITenantEntity
{
    public Guid TenantId { get; private set; }
    public string ModuleCode { get; private set; } = default!;
    public bool IsEnabled { get; private set; }
    public string? ConfigJson { get; private set; }
    public DateTime? EnabledAtUtc { get; private set; }
    public DateTime? DisabledAtUtc { get; private set; }

    private TenantModule() { }

    public TenantModule(Guid tenantId, string moduleCode, bool isEnabled, string? configJson = null)
    {
        TenantId = tenantId;
        ModuleCode = moduleCode.Trim().ToLowerInvariant();
        SetEnabled(isEnabled, configJson);
    }

    public void SetEnabled(bool isEnabled, string? configJson = null)
    {
        IsEnabled = isEnabled;
        if (configJson is not null) ConfigJson = configJson;
        if (isEnabled)
            EnabledAtUtc = DateTime.UtcNow;
        else
            DisabledAtUtc = DateTime.UtcNow;
    }
}
