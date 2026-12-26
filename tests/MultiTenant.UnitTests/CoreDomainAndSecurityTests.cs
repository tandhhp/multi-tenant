using MultiTenant.BuildingBlocks.Domain;
using MultiTenant.BuildingBlocks.Infrastructure.Tenancy;
using MultiTenant.Modules.Identity.Infrastructure.Services;
using MultiTenant.Modules.Tenancy.Domain.Entities;

namespace MultiTenant.UnitTests;

public sealed class CoreDomainAndSecurityTests
{
    [Fact]
    public void Tenant_NormalizesCode_AndThrowsOnEmpty()
    {
        var tenant = new Tenant("  My-Shop  ", "My Shop");
        Assert.Equal("my-shop", tenant.Code);
        Assert.NotEqual(Guid.Empty, tenant.Id);

        Assert.Throws<DomainException>(() => new Tenant("   ", "Valid Name"));
        Assert.Throws<DomainException>(() => new Tenant("valid", "  "));
    }

    [Fact]
    public void TenantDomain_StripsPort_AndNormalizesLowerCase()
    {
        var domain = new TenantDomain(Guid.CreateVersion7(), "  Shop1.LOCALHOST:3000 ");
        Assert.Equal("shop1.localhost", domain.Domain);
    }

    [Fact]
    public void PasswordHasher_HashesAndVerifiesCorrectly()
    {
        var hasher = new Pbkdf2PasswordHasher();
        var hash = hasher.Hash("StrongPass@2026!");

        Assert.True(hasher.Verify("StrongPass@2026!", hash));
        Assert.False(hasher.Verify("WrongPass", hash));
    }

    [Fact]
    public void TenantContext_NestedSystemBypass_RestoresStateCorrectly()
    {
        var ctx = new TenantContext();
        var tenantId = Guid.CreateVersion7();
        ctx.SetTenant(tenantId, "shop1");

        Assert.False(ctx.IsSystemBypass);
        using (ctx.BeginSystemBypass())
        {
            Assert.True(ctx.IsSystemBypass);
            using (ctx.BeginSystemBypass())
            {
                Assert.True(ctx.IsSystemBypass);
            }
            Assert.True(ctx.IsSystemBypass);
        }
        Assert.False(ctx.IsSystemBypass);
        Assert.Equal(tenantId, ctx.TenantId);
    }
}
