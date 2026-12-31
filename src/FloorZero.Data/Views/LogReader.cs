using Dapper;
using FloorZero.Core.Activity;
using FloorZero.Core.Events;

namespace FloorZero.Data.Views;

public sealed class LogReader(Database db, Guid companyId)
{
    private const int ListedText = ActivityText.DetailRead;

    private static readonly string Listed = EventRow.Select($"LEFT(summary, {ListedText})",
        $"CASE WHEN kind IN ('{string.Join("', '", ActivityText.KindsReadingDetail)}') THEN LEFT(detail, {ListedText}) END");

    // Newest first, the texts of a row are only its beginning
    public async Task<IReadOnlyList<StoredEvent>> PageAsync(LogFilter filter, long? before, int count, CancellationToken ct)
    {
        if (filter.People is { Count: 0 }) return [];

        var parameters = new DynamicParameters(new { companyId, count, cost = FloorEvent.CostKind });
        var conditions = new List<string> { "company_id = @companyId", "kind <> @cost" };
        if (before is not null)
        {
            conditions.Add("id < @before");
            parameters.Add("before", before);
        }

        if (filter.PersonId is not null)
        {
            conditions.Add("person_id = @person");
            parameters.Add("person", filter.PersonId);
        }

        if (filter.People is not null)
        {
            conditions.Add("person_id IN @people");
            parameters.Add("people", filter.People);
        }

        if (filter.Group is { } group) conditions.Add(LogGroupSql.Condition(group, parameters));
        else if (!filter.Details) conditions.Add($"NOT {LogGroupSql.Condition(LogGroup.Details, parameters)}");

        var sql = $"{Listed} {LogIndexHint.For(filter)} WHERE {string.Join(" AND ", conditions)} ORDER BY id DESC LIMIT @count";
        return await ReadAsync(sql, parameters, ct);
    }

    public async Task<StoredEvent?> EntryAsync(long id, CancellationToken ct)
    {
        var rows = await ReadAsync($"{EventRow.Select()} WHERE company_id = @companyId AND id = @id", new { companyId, id }, ct);
        return rows.SingleOrDefault();
    }

    private async Task<IReadOnlyList<StoredEvent>> ReadAsync(string sql, object parameters, CancellationToken ct)
    {
        await using var connection = await db.OpenAsync(ct);
        var rows = await connection.QueryAsync<EventRow>(new CommandDefinition(sql, parameters, cancellationToken: ct));
        return rows.Select(row => row.ToStored()).ToList();
    }
}
