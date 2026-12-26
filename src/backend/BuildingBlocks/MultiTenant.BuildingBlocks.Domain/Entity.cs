namespace MultiTenant.BuildingBlocks.Domain;

public abstract class Entity : IAuditableEntity, ISoftDeletable
{
    private readonly List<IDomainEvent> _domainEvents = [];

    public Guid Id { get; protected set; } = Guid.CreateVersion7();
    public DateTime CreatedAtUtc { get; protected set; } = DateTime.UtcNow;
    public Guid? CreatedBy { get; protected set; }
    public DateTime? UpdatedAtUtc { get; protected set; }
    public Guid? UpdatedBy { get; protected set; }
    public bool IsDeleted { get; protected set; }
    public DateTime? DeletedAtUtc { get; protected set; }
    public Guid? DeletedBy { get; protected set; }
    public byte[] RowVersion { get; protected set; } = [];

    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

    protected void RaiseDomainEvent(IDomainEvent domainEvent) => _domainEvents.Add(domainEvent);

    public void ClearDomainEvents() => _domainEvents.Clear();

    public void SetCreatedAudit(Guid? userId, DateTime utcNow)
    {
        CreatedAtUtc = utcNow;
        CreatedBy = userId;
    }

    public void SetUpdatedAudit(Guid? userId, DateTime utcNow)
    {
        UpdatedAtUtc = utcNow;
        UpdatedBy = userId;
    }

    public void SoftDelete(Guid? deletedBy, DateTime utcNow)
    {
        if (IsDeleted) return;
        IsDeleted = true;
        DeletedAtUtc = utcNow;
        DeletedBy = deletedBy;
    }
}
