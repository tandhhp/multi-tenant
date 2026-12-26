using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using MultiTenant.BuildingBlocks.Application;
using MultiTenant.BuildingBlocks.Domain;

namespace MultiTenant.BuildingBlocks.Infrastructure.Persistence;

public sealed class AuditAndSoftDeleteSaveChangesInterceptor(ICurrentUser currentUser)
    : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result)
    {
        ApplyConventions(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        ApplyConventions(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void ApplyConventions(DbContext? context)
    {
        if (context is null) return;

        var now = DateTime.UtcNow;
        var userId = currentUser.UserId;

        foreach (var entry in context.ChangeTracker.Entries())
        {
            if (entry.State == EntityState.Added && entry.Entity is IAuditableEntity added)
            {
                added.SetCreatedAudit(userId, now);
            }
            else if (entry.State == EntityState.Modified && entry.Entity is IAuditableEntity modified)
            {
                modified.SetUpdatedAudit(userId, now);
            }
            else if (entry.State == EntityState.Deleted && entry.Entity is ISoftDeletable softDeletable)
            {
                entry.State = EntityState.Modified;
                softDeletable.SoftDelete(userId, now);
                if (entry.Entity is IAuditableEntity deletedAudit)
                {
                    deletedAudit.SetUpdatedAudit(userId, now);
                }
            }
        }
    }
}
