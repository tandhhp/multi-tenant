using MultiTenant.BuildingBlocks.Domain;

namespace MultiTenant.Modules.Tenancy.Domain.Entities;

public enum TenantStatus
{
    Active = 1,
    Suspended = 2,
    Archived = 3
}

public sealed class Tenant : Entity
{
    public string Code { get; private set; } = default!;
    public string Name { get; private set; } = default!;
    public TenantStatus Status { get; private set; } = TenantStatus.Active;
    public string DefaultLocale { get; private set; } = "vi-VN";
    public string? ThemeConfigJson { get; private set; }

    private Tenant() { }

    public Tenant(string code, string name, string defaultLocale = "vi-VN", string? themeConfigJson = null)
    {
        SetCode(code);
        Update(name, TenantStatus.Active, defaultLocale, themeConfigJson);
    }

    public void SetCode(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new DomainException("tenancy.invalid_code", "Tenant code is required.");

        Code = code.Trim().ToLowerInvariant();
    }

    public void Update(string name, TenantStatus status, string defaultLocale, string? themeConfigJson)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("tenancy.invalid_name", "Tenant name is required.");

        Name = name.Trim();
        Status = status;
        DefaultLocale = string.IsNullOrWhiteSpace(defaultLocale) ? "vi-VN" : defaultLocale.Trim();
        ThemeConfigJson = themeConfigJson;
    }
}
