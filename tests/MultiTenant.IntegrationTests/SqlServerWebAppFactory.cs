using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Testcontainers.MsSql;

namespace MultiTenant.IntegrationTests;

public sealed class SqlServerWebAppFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private MsSqlContainer? _container;
    private string _databaseName = $"MultiTenantTest_{Guid.NewGuid():N}";
    private string _masterConnectionString = string.Empty;
    public string ConnectionString { get; private set; } = string.Empty;

    public const string SuperAdminEmail = "superadmin@test.local";
    public const string SuperAdminPassword = "TestSuperAdmin@123!";
    public const string TestJwtSigningKey = "integration-test-jwt-signing-key-at-least-32-chars!";

    public async Task InitializeAsync()
    {
        var customSql = Environment.GetEnvironmentVariable("TEST_SQLSERVER_CONNECTION_STRING");
        if (!string.IsNullOrWhiteSpace(customSql))
        {
            var builder = new SqlConnectionStringBuilder(customSql) { InitialCatalog = _databaseName };
            ConnectionString = builder.ConnectionString;
            builder.InitialCatalog = "master";
            _masterConnectionString = builder.ConnectionString;
            return;
        }

        try
        {
            _container = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();
            await _container.StartAsync();
            ConnectionString = _container.GetConnectionString();
        }
        catch
        {
            // Fallback to local SQLEXPRESS when Docker is unavailable on dev workstation.
            var fallback = $"Server=.\\SQLEXPRESS;Database={_databaseName};Trusted_Connection=True;TrustServerCertificate=True";
            ConnectionString = fallback;
            _masterConnectionString = "Server=.\\SQLEXPRESS;Database=master;Trusted_Connection=True;TrustServerCertificate=True";
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:DefaultConnection", ConnectionString);
        builder.UseSetting("ConnectionStrings:Redis", "");
        builder.UseSetting("Hangfire:Enabled", "false");
        builder.UseSetting("Database:AutoInitialize", "true");
        builder.UseSetting("Jwt:SigningKey", TestJwtSigningKey);
        builder.UseSetting("Seed:SuperAdminEmail", SuperAdminEmail);
        builder.UseSetting("Seed:SuperAdminPassword", SuperAdminPassword);
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        if (_container is not null)
        {
            await _container.DisposeAsync();
        }
        else if (!string.IsNullOrWhiteSpace(_masterConnectionString))
        {
            try
            {
                await using var conn = new SqlConnection(_masterConnectionString);
                await conn.OpenAsync();
                await using var cmd = conn.CreateCommand();
                cmd.CommandText = $"""
                    IF DB_ID(N'{_databaseName}') IS NOT NULL
                    BEGIN
                        ALTER DATABASE [{_databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                        DROP DATABASE [{_databaseName}];
                    END
                    """;
                await cmd.ExecuteNonQueryAsync();
            }
            catch
            {
                // Best-effort cleanup
            }
        }
    }
}
