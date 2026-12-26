namespace MultiTenant.BuildingBlocks.Domain;

public interface ITenantEntity
{
    Guid TenantId { get; }
}

public interface ISoftDeletable
{
    bool IsDeleted { get; }
    DateTime? DeletedAtUtc { get; }
    Guid? DeletedBy { get; }
    void SoftDelete(Guid? deletedBy, DateTime utcNow);
}

public interface IAuditableEntity
{
    DateTime CreatedAtUtc { get; }
    Guid? CreatedBy { get; }
    DateTime? UpdatedAtUtc { get; }
    Guid? UpdatedBy { get; }
    void SetCreatedAudit(Guid? userId, DateTime utcNow);
    void SetUpdatedAudit(Guid? userId, DateTime utcNow);
}
