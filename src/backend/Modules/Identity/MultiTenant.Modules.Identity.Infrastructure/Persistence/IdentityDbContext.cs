using Microsoft.EntityFrameworkCore;
using MultiTenant.BuildingBlocks.Application;
using MultiTenant.BuildingBlocks.Infrastructure.Persistence;
using MultiTenant.Modules.Identity.Domain.Entities;

namespace MultiTenant.Modules.Identity.Infrastructure.Persistence;

public sealed class IdentityDbContext(
    DbContextOptions<IdentityDbContext> options,
    ITenantContext tenantContext)
    : ModuleDbContextBase(options, tenantContext)
{
    protected override string SchemaName => "identity";

    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<TenantMembership> TenantMemberships => Set<TenantMembership>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<MemberRole> MemberRoles => Set<MemberRole>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>(b =>
        {
            b.ToTable("Users");
            b.Property(x => x.Email).HasMaxLength(256).IsRequired();
            b.Property(x => x.PasswordHash).HasMaxLength(512).IsRequired();
            b.Property(x => x.FullName).HasMaxLength(200).IsRequired();
            b.HasIndex(x => x.Email).IsUnique().HasFilter("[IsDeleted] = 0");
        });

        modelBuilder.Entity<RefreshToken>(b =>
        {
            b.ToTable("RefreshTokens");
            b.Property(x => x.TokenHash).HasMaxLength(256).IsRequired();
            b.HasIndex(x => x.TokenHash).IsUnique();
            b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<TenantMembership>(b =>
        {
            b.ToTable("TenantMemberships");
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.UserId }).IsUnique().HasFilter("[IsDeleted] = 0");
            b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Role>(b =>
        {
            b.ToTable("Roles");
            b.Property(x => x.Code).HasMaxLength(64).IsRequired();
            b.Property(x => x.Name).HasMaxLength(128).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.Code }).IsUnique().HasFilter("[IsDeleted] = 0");
            b.HasQueryFilter(r => !r.IsDeleted && (TenantContext.IsSystemBypass || r.TenantId == null || r.TenantId == TenantContext.TenantId));
        });

        modelBuilder.Entity<RolePermission>(b =>
        {
            b.ToTable("RolePermissions");
            b.Property(x => x.PermissionCode).HasMaxLength(128).IsRequired();
            b.HasIndex(x => new { x.RoleId, x.PermissionCode }).IsUnique().HasFilter("[IsDeleted] = 0");
            b.HasOne<Role>().WithMany().HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<MemberRole>(b =>
        {
            b.ToTable("MemberRoles");
            b.HasIndex(x => new { x.TenantId, x.MembershipId, x.RoleId }).IsUnique().HasFilter("[IsDeleted] = 0");
            b.HasOne<TenantMembership>().WithMany().HasForeignKey(x => x.MembershipId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Role>().WithMany().HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
