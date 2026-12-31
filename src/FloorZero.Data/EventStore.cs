using System.Data.Common;
using System.Globalization;
using Dapper;
using FloorZero.Core.Events;
using MySqlConnector;

namespace FloorZero.Data;

public sealed class EventStore(Database db) : IEventWriter
{
    private const int LockRetries = 3;

    private static readonly HashSet<MySqlErrorCode> DataErrors =
    [
        MySqlErrorCode.DataTooLong,
        MySqlErrorCode.TruncatedWrongValue,
        MySqlErrorCode.TruncatedWrongValueForField,
        MySqlErrorCode.WarningDataOutOfRange,
        MySqlErrorCode.ColumnCannotBeNull,
        MySqlErrorCode.InvalidCharacterString,
        MySqlErrorCode.PacketTooLarge,
    ];

    internal static bool IsDataError(MySqlErrorCode code) => DataErrors.Contains(code);

    internal static bool IsLockConflict(MySqlErrorCode code) => code is MySqlErrorCode.LockDeadlock or MySqlErrorCode.LockWaitTimeout;

    // The server answered and refused the statement, not the connection (08) or the login (28)
    public static bool IsStatementError(DbException exception) =>
        exception.SqlState is { } state && !state.StartsWith("08", StringComparison.Ordinal) && !state.StartsWith("28", StringComparison.Ordinal)
        && exception is not MySqlException
        {
            ErrorCode: MySqlErrorCode.DatabaseAccessDenied or MySqlErrorCode.UnknownDatabase
                or MySqlErrorCode.TooManyUserConnections or MySqlErrorCode.UserLimitReached
                or MySqlErrorCode.HostIsBlocked or MySqlErrorCode.HostNotPrivileged,
        };

    public async Task AppendAsync(IReadOnlyList<FloorEvent> events, CancellationToken ct)
    {
        if (events.Count == 0) return;

        await using var connection = await db.OpenAsync(ct);
        foreach (var batch in EventBatches.Split(events))
        {
            await InsertAsync(connection, batch, ct);
        }
    }

    private static async Task InsertAsync(MySqlConnection connection, IReadOnlyList<FloorEvent> batch, CancellationToken ct)
    {
        var parameters = new DynamicParameters();
        var rows = new string[batch.Count];
        for (var i = 0; i < batch.Count; i++)
        {
            var e = batch[i];
            rows[i] = $"(@uid{i}, @company{i}, @device{i}, @person{i}, @order{i}, @session{i}, @kind{i}, @summary{i}, @detail{i}, @at{i})";
            parameters.Add($"uid{i}", e.Uid);
            parameters.Add($"company{i}", e.CompanyId);
            parameters.Add($"device{i}", e.DeviceId);
            parameters.Add($"person{i}", e.PersonId);
            parameters.Add($"order{i}", e.OrderId);
            parameters.Add($"session{i}", e.SessionId);
            parameters.Add($"kind{i}", e.Kind);
            parameters.Add($"summary{i}", e.Summary);
            parameters.Add($"detail{i}", e.Detail);
            parameters.Add($"at{i}", e.At.UtcDateTime);
        }

        var sql = $"""
            INSERT INTO events (uid, company_id, device_id, person_id, order_id, session_id, kind, summary, detail, at)
            VALUES {string.Join(", ", rows)}
            ON DUPLICATE KEY UPDATE uid = uid
            """;
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await connection.ExecuteAsync(new CommandDefinition(sql, parameters, cancellationToken: ct));
                await InsertCostsAsync(connection, batch, ct);
                return;
            }
            catch (MySqlException exception) when (IsDataError(exception.ErrorCode))
            {
                throw new EventRejectedException(exception);
            }
            catch (MySqlException exception) when (IsLockConflict(exception.ErrorCode) && attempt < LockRetries)
            {
            }
        }
    }

    // The uid counts a cost once, a row of an unknown session is dropped instead of blocking the log
    private static async Task InsertCostsAsync(MySqlConnection connection, IReadOnlyList<FloorEvent> batch, CancellationToken ct)
    {
        foreach (var cost in batch.Where(e => e.Kind == FloorEvent.CostKind && e.SessionId is not null))
        {
            await connection.ExecuteAsync(new CommandDefinition(
                "INSERT IGNORE INTO `usage` (uid, company_id, session_id, cost_usd, at) VALUES (@uid, @company, @session, @amount, @at)",
                new
                {
                    uid = cost.Uid,
                    company = cost.CompanyId,
                    session = cost.SessionId,
                    amount = decimal.Parse(cost.Summary, CultureInfo.InvariantCulture),
                    at = cost.At.UtcDateTime,
                },
                cancellationToken: ct));
        }
    }
}
