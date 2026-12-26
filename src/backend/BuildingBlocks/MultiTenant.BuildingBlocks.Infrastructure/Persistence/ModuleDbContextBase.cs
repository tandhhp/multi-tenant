using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using MultiTenant.BuildingBlocks.Application;
using MultiTenant.BuildingBlocks.Domain;

namespace MultiTenant.BuildingBlocks.Infrastructure.Persistence;

public abstract class ModuleDbContextBase(
    DbContextOptions options,
    ITenantContext tenantContext) : DbContext(options)
{
    protected ITenantContext TenantContext { get; } = tenantContext;

    protected abstract string SchemaName { get; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(SchemaName);
        base.OnModelCreating(modelBuilder);

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            var clrType = entityType.ClrType;

            if (typeof(Entity).IsAssignableFrom(clrType))
            {
                modelBuilder.Entity(clrType, builder =>
                {
                    builder.HasKey(nameof(Entity.Id));
                    builder.Property(nameof(Entity.Id)).ValueGeneratedNever();
                    builder.Property(nameof(Entity.RowVersion)).IsRowVersion();
                });
            }

            var isTenantEntity = typeof(ITenantEntity).IsAssignableFrom(clrType);
            var isSoftDeletable = typeof(ISoftDeletable).IsAssignableFrom(clrType);

            if (isTenantEntity || isSoftDeletable)
            {
                var parameter = Expression.Parameter(clrType, "e");
                Expression? filterBody = null;

                if (isSoftDeletable)
                {
                    var isDeletedProp = Expression.Property(parameter, nameof(ISoftDeletable.IsDeleted));
                    filterBody = Expression.Not(isDeletedProp);
                }

                if (isTenantEntity)
                {
                    var contextConst = Expression.Constant(this);
                    var tenantContextProp = Expression.Property(contextConst, nameof(TenantContext));
                    var isSystemBypassProp = Expression.Property(tenantContextProp, nameof(ITenantContext.IsSystemBypass));
                    var currentTenantIdProp = Expression.Property(tenantContextProp, nameof(ITenantContext.TenantId));
                    var entityTenantIdProp = Expression.Property(parameter, nameof(ITenantEntity.TenantId));
                    var entityTenantIdNullable = Expression.Convert(entityTenantIdProp, typeof(Guid?));

                    var tenantMatch = Expression.AndAlso(
                        Expression.NotEqual(currentTenantIdProp, Expression.Constant(null, typeof(Guid?))),
                        Expression.Equal(entityTenantIdNullable, currentTenantIdProp));

                    var tenantFilter = Expression.OrElse(isSystemBypassProp, tenantMatch);
                    filterBody = filterBody is null ? tenantFilter : Expression.AndAlso(filterBody, tenantFilter);
                }

                if (filterBody is not null)
                {
                    var lambda = Expression.Lambda(filterBody, parameter);
                    modelBuilder.Entity(clrType).HasQueryFilter(lambda);
                }
            }
        }
    }
}
