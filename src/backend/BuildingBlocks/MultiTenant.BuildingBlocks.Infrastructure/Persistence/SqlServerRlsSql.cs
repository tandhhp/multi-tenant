namespace MultiTenant.BuildingBlocks.Infrastructure.Persistence;

public static class SqlServerRlsSql
{
    public static string EnsureRlsFunctionSql => """
        IF NOT EXISTS (SELECT 1 FROM sys.schemas WHERE name = N'rls')
            EXEC(N'CREATE SCHEMA [rls]');

        IF OBJECT_ID(N'[rls].[fn_TenantAccessPredicate]', N'IF') IS NULL
        BEGIN
            EXEC(N'
            CREATE FUNCTION [rls].[fn_TenantAccessPredicate](@TenantId uniqueidentifier)
            RETURNS TABLE
            WITH SCHEMABINDING
            AS
            RETURN SELECT 1 AS fn_access_result
            WHERE
                CAST(SESSION_CONTEXT(N''IsSystemBypass'') AS int) = 1
                OR @TenantId = TRY_CAST(SESSION_CONTEXT(N''TenantId'') AS uniqueidentifier);
            ');
        END
        """;

    public static string EnsureTablePolicySql(string schema, string table) => $"""
        IF NOT EXISTS (
            SELECT 1 FROM sys.security_policies sp
            JOIN sys.schemas s ON sp.schema_id = s.schema_id
            WHERE s.name = N'rls' AND sp.name = N'Policy_{schema}_{table}'
        )
        BEGIN
            EXEC(N'
            CREATE SECURITY POLICY [rls].[Policy_{schema}_{table}]
            ADD FILTER PREDICATE [rls].[fn_TenantAccessPredicate]([TenantId]) ON [{schema}].[{table}],
            ADD BLOCK PREDICATE [rls].[fn_TenantAccessPredicate]([TenantId]) ON [{schema}].[{table}]
            WITH (STATE = ON);
            ');
        END
        """;
}
