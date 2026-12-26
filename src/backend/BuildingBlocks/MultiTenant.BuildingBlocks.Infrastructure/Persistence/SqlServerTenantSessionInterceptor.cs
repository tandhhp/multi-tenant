using System.Data;
using System.Data.Common;
using System.Runtime.CompilerServices;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore.Diagnostics;
using MultiTenant.BuildingBlocks.Application;

namespace MultiTenant.BuildingBlocks.Infrastructure.Persistence;

public sealed class SqlServerTenantSessionInterceptor(ITenantContext tenantContext)
    : DbCommandInterceptor, IDbConnectionInterceptor
{
    public Task ConnectionClosedAsync(DbConnection connection, ConnectionEndEventData eventData)
    {
        ConnectionStates.Remove(connection);
        return Task.CompletedTask;
    }

    public void ConnectionClosed(DbConnection connection, ConnectionEndEventData eventData)
    {
        ConnectionStates.Remove(connection);
    }
    private sealed class SessionState(Guid? tenantId, bool isBypass)
    {
        public Guid? TenantId { get; set; } = tenantId;
        public bool IsBypass { get; set; } = isBypass;
    }

    private static readonly ConditionalWeakTable<DbConnection, SessionState> ConnectionStates = new();

    public override InterceptionResult<DbDataReader> ReaderExecuting(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
    {
        EnsureSessionContext(command);
        return base.ReaderExecuting(command, eventData, result);
    }

    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        await EnsureSessionContextAsync(command, cancellationToken);
        return await base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
    }

    public override InterceptionResult<int> NonQueryExecuting(
        DbCommand command, CommandEventData eventData, InterceptionResult<int> result)
    {
        EnsureSessionContext(command);
        return base.NonQueryExecuting(command, eventData, result);
    }

    public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        await EnsureSessionContextAsync(command, cancellationToken);
        return await base.NonQueryExecutingAsync(command, eventData, result, cancellationToken);
    }

    public override InterceptionResult<object> ScalarExecuting(
        DbCommand command, CommandEventData eventData, InterceptionResult<object> result)
    {
        EnsureSessionContext(command);
        return base.ScalarExecuting(command, eventData, result);
    }

    public override async ValueTask<InterceptionResult<object>> ScalarExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<object> result,
        CancellationToken cancellationToken = default)
    {
        await EnsureSessionContextAsync(command, cancellationToken);
        return await base.ScalarExecutingAsync(command, eventData, result, cancellationToken);
    }

    private void EnsureSessionContext(DbCommand command)
    {
        if (command.Connection is not SqlConnection conn) return;
        if (!NeedsSync(conn, out var targetTenant, out var targetBypass)) return;

        using DbCommand syncCmd = conn.CreateCommand();
        syncCmd.Transaction = command.Transaction;
        ConfigureCommand(syncCmd, targetTenant, targetBypass);
        syncCmd.ExecuteNonQuery();
        MarkSynced(conn, targetTenant, targetBypass);
    }

    private async Task EnsureSessionContextAsync(DbCommand command, CancellationToken ct)
    {
        if (command.Connection is not SqlConnection conn) return;
        if (!NeedsSync(conn, out var targetTenant, out var targetBypass)) return;

        await using DbCommand syncCmd = conn.CreateCommand();
        syncCmd.Transaction = command.Transaction;
        ConfigureCommand(syncCmd, targetTenant, targetBypass);
        await syncCmd.ExecuteNonQueryAsync(ct);
        MarkSynced(conn, targetTenant, targetBypass);
    }

    private bool NeedsSync(DbConnection conn, out Guid? targetTenant, out bool targetBypass)
    {
        targetTenant = tenantContext.TenantId;
        targetBypass = tenantContext.IsSystemBypass;

        if (ConnectionStates.TryGetValue(conn, out var state)
            && state.TenantId == targetTenant
            && state.IsBypass == targetBypass)
        {
            return false;
        }
        return true;
    }

    private static void MarkSynced(DbConnection conn, Guid? tenantId, bool isBypass)
    {
        if (ConnectionStates.TryGetValue(conn, out var state))
        {
            state.TenantId = tenantId;
            state.IsBypass = isBypass;
        }
        else
        {
            ConnectionStates.Add(conn, new SessionState(tenantId, isBypass));
        }
    }

    private static void ConfigureCommand(DbCommand cmd, Guid? tenantId, bool isBypass)
    {
        cmd.CommandText = """
            EXEC sp_set_session_context @key = N'TenantId', @value = @tenantId, @read_only = 0;
            EXEC sp_set_session_context @key = N'IsSystemBypass', @value = @isBypass, @read_only = 0;
            """;

        var tenantParam = cmd.CreateParameter();
        tenantParam.ParameterName = "@tenantId";
        tenantParam.DbType = DbType.Guid;
        tenantParam.Value = tenantId.HasValue ? tenantId.Value : DBNull.Value;
        cmd.Parameters.Add(tenantParam);

        var bypassParam = cmd.CreateParameter();
        bypassParam.ParameterName = "@isBypass";
        bypassParam.DbType = DbType.Int32;
        bypassParam.Value = isBypass ? 1 : 0;
        cmd.Parameters.Add(bypassParam);
    }
}
