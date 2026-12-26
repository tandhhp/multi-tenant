using MultiTenant.BuildingBlocks.Domain;

namespace MultiTenant.Modules.Tenancy.Domain.Entities;

public sealed class TenantDomain : Entity, ITenantEntity
{
    public Guid TenantId { get; private set; }
    public string Domain { get; private set; } = default!;
    public bool IsPrimary { get; private set; }
    public bool IsVerified { get; private set; }

    private TenantDomain() { }

    public TenantDomain(Guid tenantId, string domain, bool isPrimary = false, bool isVerified = true)
    {
        if (tenantId == Guid.Empty)
            throw new DomainException("tenancy.invalid_tenant", "TenantId is required.");
        if (string.IsNullOrWhiteSpace(domain))
            throw new DomainException("tenancy.invalid_domain", "Domain is required.");

        TenantId = tenantId;
        Domain = NormalizeDomain(domain);
        IsPrimary = isPrimary;
        IsVerified = isVerified;
    }

    public void SetPrimary(bool isPrimary) => IsPrimary = isPrimary;
    public void MarkVerified(bool isVerified) => IsVerified = isVerified;

    public static string NormalizeDomain(string domain)
    {
        var cleaned = domain.Trim().ToLowerInvariant();
        var colonIdx = cleaned.IndexOf(':');
        return colonIdx > 0 ? cleaned[..colonIdx] : cleaned;
    }
}
