using Microsoft.EntityFrameworkCore;
using MultiTenant.BuildingBlocks.Application;
using MultiTenant.BuildingBlocks.Infrastructure.Persistence;
using MultiTenant.Modules.Tenancy.Domain.Entities;

namespace MultiTenant.Modules.Tenancy.Infrastructure.Persistence;

public sealed class TenancyDbContext(
    DbContextOptions<TenancyDbContext> options,
    ITenantContext tenantContext)
    : ModuleDbContextBase(options, tenantContext)
{
    protected override string SchemaName => "tenancy";

    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<TenantDomain> TenantDomains => Set<TenantDomain>();
    public DbSet<ModuleDefinition> ModuleDefinitions => Set<ModuleDefinition>();
    public DbSet<TenantModule> TenantModules => Set<TenantModule>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Tenant>(b =>
        {
            b.ToTable("Tenants");
            b.Property(x => x.Code).HasMaxLength(64).IsRequired();
            b.Property(x => x.Name).HasMaxLength(200).IsRequired();
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
            b.Property(x => x.DefaultLocale).HasMaxLength(16).IsRequired();
            b.HasIndex(x => x.Code).IsUnique().HasFilter("[IsDeleted] = 0");
        });

        modelBuilder.Entity<TenantDomain>(b =>
        {
            b.ToTable("TenantDomains");
            b.Property(x => x.Domain).HasMaxLength(255).IsRequired();
            b.HasIndex(x => x.Domain).IsUnique().HasFilter("[IsDeleted] = 0");
            b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ModuleDefinition>(b =>
        {
            b.ToTable("ModuleDefinitions");
            b.Property(x => x.Code).HasMaxLength(64).IsRequired();
            b.Property(x => x.Name).HasMaxLength(200).IsRequired();
            b.Property(x => x.Category).HasMaxLength(64).IsRequired();
            b.Property(x => x.DependsOnJson).HasMaxLength(1000).IsRequired();
            b.HasIndex(x => x.Code).IsUnique().HasFilter("[IsDeleted] = 0");
        });

        modelBuilder.Entity<TenantModule>(b =>
        {
            b.ToTable("TenantModules");
            b.Property(x => x.ModuleCode).HasMaxLength(64).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.ModuleCode }).IsUnique().HasFilter("[IsDeleted] = 0");
            b.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
