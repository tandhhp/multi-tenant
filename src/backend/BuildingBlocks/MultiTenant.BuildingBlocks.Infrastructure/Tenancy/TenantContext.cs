using MultiTenant.BuildingBlocks.Application;

namespace MultiTenant.BuildingBlocks.Infrastructure.Tenancy;

public sealed class TenantContext : ITenantContext
{
    private int _systemBypassDepth;

    public Guid? TenantId { get; private set; }
    public string? TenantCode { get; private set; }
    public bool IsSystemBypass => _systemBypassDepth > 0;

    public void SetTenant(Guid tenantId, string? tenantCode = null)
    {
        if (tenantId == Guid.Empty)
            throw new ArgumentException("TenantId cannot be empty.", nameof(tenantId));

        TenantId = tenantId;
        TenantCode = tenantCode;
    }

    public void Clear()
    {
        TenantId = null;
        TenantCode = null;
    }

    public IDisposable BeginSystemBypass()
    {
        _systemBypassDepth++;
        return new BypassScope(this);
    }

    private sealed class BypassScope(TenantContext owner) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            if (owner._systemBypassDepth > 0)
                owner._systemBypassDepth--;
        }
    }
}
