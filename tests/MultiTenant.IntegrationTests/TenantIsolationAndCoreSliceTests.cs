using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MultiTenant.BuildingBlocks.Application;
using MultiTenant.Modules.Identity.Application.Services;
using MultiTenant.Modules.Identity.Domain.Entities;
using MultiTenant.Modules.Identity.Infrastructure.Persistence;
using MultiTenant.Modules.Tenancy.Application.Services;
using MultiTenant.Modules.Tenancy.Contracts;
using MultiTenant.Modules.Tenancy.Domain.Entities;

namespace MultiTenant.IntegrationTests;

public sealed class TenantIsolationAndCoreSliceTests(SqlServerWebAppFactory factory)
    : IClassFixture<SqlServerWebAppFactory>
{
    private async Task<string> LoginAsSuperAdminAsync(HttpClient client)
    {
        var resp = await client.PostAsJsonAsync("/api/v1/auth/login",
            new LoginRequest(SqlServerWebAppFactory.SuperAdminEmail, SqlServerWebAppFactory.SuperAdminPassword));
        resp.EnsureSuccessStatusCode();
        var body = await resp.Content.ReadFromJsonAsync<LoginResponse>();
        return body!.AccessToken;
    }

    [Fact]
    public async Task TenantIsolation_ApiMiddleware_QueryFilter_And_SqlServerRls_PreventCrossTenantAccess()
    {
        using var adminClient = factory.CreateClient();
        var superToken = await LoginAsSuperAdminAsync(adminClient);
        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", superToken);

        // 1. Create Tenant A and Tenant B
        var createA = await adminClient.PostAsJsonAsync("/api/v1/tenants",
            new CreateTenantRequest("tenant-a", "Website A", "vi-VN", "site-a.test"));
        createA.EnsureSuccessStatusCode();
        var tenantA = (await createA.Content.ReadFromJsonAsync<TenantDto>())!;

        var createB = await adminClient.PostAsJsonAsync("/api/v1/tenants",
            new CreateTenantRequest("tenant-b", "Website B", "vi-VN", "site-b.test"));
        createB.EnsureSuccessStatusCode();
        var tenantB = (await createB.Content.ReadFromJsonAsync<TenantDto>())!;

        // 2. Get system role 'tenant_admin'
        using var roleReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/identity/roles");
        roleReq.Headers.Add("X-Tenant-Id", tenantA.Id.ToString());
        var rolesResp = await adminClient.SendAsync(roleReq);
        rolesResp.EnsureSuccessStatusCode();
        var roles = (await rolesResp.Content.ReadFromJsonAsync<List<RoleDto>>())!;
        var tenantAdminRole = roles.First(r => r.Code == "tenant_admin");

        // 3. Add User A to Tenant A, User B to Tenant B
        using var addUserAReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/identity/members")
        {
            Content = JsonContent.Create(new AddMemberRequest("usera@test.local", "User A", "UserA@12345!", [tenantAdminRole.Id]))
        };
        addUserAReq.Headers.Add("X-Tenant-Id", tenantA.Id.ToString());
        (await adminClient.SendAsync(addUserAReq)).EnsureSuccessStatusCode();

        using var addUserBReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/identity/members")
        {
            Content = JsonContent.Create(new AddMemberRequest("userb@test.local", "User B", "UserB@12345!", [tenantAdminRole.Id]))
        };
        addUserBReq.Headers.Add("X-Tenant-Id", tenantB.Id.ToString());
        (await adminClient.SendAsync(addUserBReq)).EnsureSuccessStatusCode();

        // 4. Login as User A -> allowed on Tenant A, FORBIDDEN on Tenant B
        using var userAClient = factory.CreateClient();
        var loginA = await userAClient.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("usera@test.local", "UserA@12345!"));
        loginA.EnsureSuccessStatusCode();
        var loginABody = (await loginA.Content.ReadFromJsonAsync<LoginResponse>())!;
        userAClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", loginABody.AccessToken);

        using var okReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/identity/members");
        okReq.Headers.Add("X-Tenant-Id", tenantA.Id.ToString());
        var okResp = await userAClient.SendAsync(okReq);
        Assert.Equal(HttpStatusCode.OK, okResp.StatusCode);
        var membersA = (await okResp.Content.ReadFromJsonAsync<PagedResult<MemberDto>>())!;
        Assert.Single(membersA.Items);
        Assert.Equal("usera@test.local", membersA.Items[0].Email);

        // Spoof X-Tenant-Id = Tenant B
        using var spoofReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/identity/members");
        spoofReq.Headers.Add("X-Tenant-Id", tenantB.Id.ToString());
        var spoofResp = await userAClient.SendAsync(spoofReq);
        Assert.Equal(HttpStatusCode.Forbidden, spoofResp.StatusCode);

        // 5. Verify EF Query Filter + SQL Server RLS directly at DB level
        using var scope = factory.Services.CreateScope();
        var tenantCtx = scope.ServiceProvider.GetRequiredService<ITenantContext>();
        var identityDb = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();

        tenantCtx.SetTenant(tenantA.Id);
        var efMembers = await identityDb.TenantMemberships.AsNoTracking().ToListAsync();
        Assert.Single(efMembers);
        Assert.Equal(tenantA.Id, efMembers[0].TenantId);

        // Raw SQL ignoring EF Query Filter, proving SQL Server RLS blocks Tenant B rows
        var rawSqlMembers = await identityDb.TenantMemberships
            .IgnoreQueryFilters()
            .Where(m => !m.IsDeleted)
            .ToListAsync();
        Assert.Single(rawSqlMembers);
        Assert.Equal(tenantA.Id, rawSqlMembers[0].TenantId);
    }

    [Fact]
    public async Task ModuleToggle_EnforcesDependencies_AndUpdatesPublicSiteContext()
    {
        using var adminClient = factory.CreateClient();
        var superToken = await LoginAsSuperAdminAsync(adminClient);
        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", superToken);

        var createResp = await adminClient.PostAsJsonAsync("/api/v1/tenants",
            new CreateTenantRequest("shop-demo", "Shop Demo", "vi-VN", "shop-demo.test"));
        createResp.EnsureSuccessStatusCode();
        var tenant = (await createResp.Content.ReadFromJsonAsync<TenantDto>())!;

        // Cannot disable core module
        var disableCore = await adminClient.PutAsJsonAsync(
            $"/api/v1/tenants/{tenant.Id}/modules/core.tenancy",
            new ToggleTenantModuleRequest(false));
        Assert.Equal(HttpStatusCode.BadRequest, disableCore.StatusCode);

        // Cannot enable commerce before media
        var enableCommerceEarly = await adminClient.PutAsJsonAsync(
            $"/api/v1/tenants/{tenant.Id}/modules/commerce",
            new ToggleTenantModuleRequest(true));
        Assert.Equal(HttpStatusCode.BadRequest, enableCommerceEarly.StatusCode);

        // Enable media then commerce
        (await adminClient.PutAsJsonAsync($"/api/v1/tenants/{tenant.Id}/modules/media", new ToggleTenantModuleRequest(true))).EnsureSuccessStatusCode();
        (await adminClient.PutAsJsonAsync($"/api/v1/tenants/{tenant.Id}/modules/commerce", new ToggleTenantModuleRequest(true))).EnsureSuccessStatusCode();

        // Public site-context resolves by host and shows enabled modules
        using var publicClient = factory.CreateClient();
        var siteResp = await publicClient.GetAsync("/api/v1/public/site-context?host=shop-demo.test");
        siteResp.EnsureSuccessStatusCode();
        var site = (await siteResp.Content.ReadFromJsonAsync<PublicSiteContextDto>())!;
        Assert.Equal(tenant.Id, site.TenantId);
        Assert.Contains("media", site.EnabledModules);
        Assert.Contains("commerce", site.EnabledModules);
    }

    [Fact]
    public async Task TenantUpdate_WithStaleRowVersion_ReturnsConflict_AndSoftDeleteHidesTenant()
    {
        using var adminClient = factory.CreateClient();
        var superToken = await LoginAsSuperAdminAsync(adminClient);
        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", superToken);

        var createResp = await adminClient.PostAsJsonAsync("/api/v1/tenants",
            new CreateTenantRequest("concurrency-site", "Initial Name", "vi-VN"));
        createResp.EnsureSuccessStatusCode();
        var created = (await createResp.Content.ReadFromJsonAsync<TenantDto>())!;

        var update1 = await adminClient.PutAsJsonAsync($"/api/v1/tenants/{created.Id}",
            new UpdateTenantRequest("Updated Name", TenantStatus.Active, "vi-VN", null, created.RowVersion));
        update1.EnsureSuccessStatusCode();

        // Stale rowVersion -> 409 Conflict
        var updateStale = await adminClient.PutAsJsonAsync($"/api/v1/tenants/{created.Id}",
            new UpdateTenantRequest("Stale Overwrite", TenantStatus.Active, "vi-VN", null, created.RowVersion));
        Assert.Equal(HttpStatusCode.Conflict, updateStale.StatusCode);

        // Soft delete -> 404 on GET
        var delResp = await adminClient.DeleteAsync($"/api/v1/tenants/{created.Id}");
        Assert.Equal(HttpStatusCode.NoContent, delResp.StatusCode);

        var getAfterDel = await adminClient.GetAsync($"/api/v1/tenants/{created.Id}");
        Assert.Equal(HttpStatusCode.NotFound, getAfterDel.StatusCode);
    }
}
