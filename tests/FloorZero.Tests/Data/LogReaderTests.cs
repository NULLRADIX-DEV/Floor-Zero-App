using Dapper;
using FloorZero.Core.Activity;
using FloorZero.Core.Events;
using FloorZero.Data;
using FloorZero.Data.Views;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Data;

public sealed class LogReaderTests(DatabaseFixture fixture) : IClassFixture<DatabaseFixture>
{
    private static readonly LogFilter All = new(Details: true);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static FloorEvent Event(Guid company, string kind = "text", string summary = "hello", string? detail = null,
        Guid? person = null) =>
        EventSamples.Create(company, summary, detail) with { Kind = kind, PersonId = person };

    private async Task<(LogReader Reader, Guid Company, Database Db)> OpenAsync()
    {
        var db = await fixture.OpenAsync(Ct);
        var company = Guid.NewGuid();
        return (new LogReader(db, company), company, db);
    }

    private static Task AppendAsync(Database db, params FloorEvent[] events) => new EventStore(db).AppendAsync(events, Ct);

    private static async Task<IReadOnlyList<string>> SummariesAsync(LogReader reader, LogFilter filter) =>
        (await reader.PageAsync(filter, null, 100, Ct)).Select(row => row.Event.Summary).ToList();

    [Fact]
    public async Task Page_goes_on_before_an_entry()
    {
        var (reader, company, db) = await OpenAsync();
        // Another device sends late, so the times contradict the order of arrival
        FloorEvent Sent(int number) => Event(company, summary: $"{number}") with { At = EventSamples.Moment.AddHours(-number % 3) };
        await AppendAsync(db, [.. Enumerable.Range(1, 5).Select(Sent)]);

        var first = await reader.PageAsync(All, null, 2, Ct);
        await AppendAsync(db, Sent(6));
        var second = await reader.PageAsync(All, first[^1].Id, 2, Ct);
        await AppendAsync(db, Sent(7));
        var last = await reader.PageAsync(All, second[^1].Id, 2, Ct);

        Assert.Equal(["5", "4"], first.Select(row => row.Event.Summary));
        Assert.Equal(["3", "2"], second.Select(row => row.Event.Summary));
        Assert.Equal(["1"], last.Select(row => row.Event.Summary));
    }

    [Fact]
    public async Task Filters_can_be_combined()
    {
        var (reader, company, db) = await OpenAsync();
        var (kai, paul) = (Guid.NewGuid(), Guid.NewGuid());
        await AppendAsync(db,
            Event(company, summary: "kai says", person: kai),
            Event(company, "tool", "Read", person: kai),
            Event(company, "tool", "Write", person: kai),
            Event(company, summary: "paul says", person: paul),
            Event(company, summary: "session says"));

        Assert.Equal(["kai says"], await SummariesAsync(reader, All with { Group = LogGroup.Messages, PersonId = kai }));
        Assert.Equal(["Write", "Read", "kai says"], await SummariesAsync(reader, All with { PersonId = kai }));
        Assert.Equal(["paul says"], await SummariesAsync(reader, All with { Group = LogGroup.Messages, People = [paul] }));
        Assert.Equal(["paul says"], await SummariesAsync(reader, All with { PersonId = paul, People = [kai, paul] }));
        Assert.Empty(await SummariesAsync(reader, All with { PersonId = paul, People = [kai] }));
        Assert.Empty(await SummariesAsync(reader, All with { People = [] }));
    }

    [Fact]
    public async Task Cost_of_a_round_is_never_listed()
    {
        var (reader, company, db) = await OpenAsync();
        var kai = Guid.NewGuid();
        await AppendAsync(db, Event(company, summary: "words", person: kai), Event(company, FloorEvent.CostKind, "0.25", person: kai));

        Assert.Equal(["words"], await SummariesAsync(reader, All));
        Assert.Equal(["words"], await SummariesAsync(reader, new LogFilter()));
        Assert.Equal(["words"], await SummariesAsync(reader, All with { PersonId = kai }));
        Assert.Empty(await SummariesAsync(reader, new LogFilter(LogGroup.Details)));
    }

    [Fact]
    public async Task Group_filter_matches_the_group_of_the_line()
    {
        var (reader, company, db) = await OpenAsync();
        (string Kind, string Summary)[] samples =
        [
            ("text", "words"), ("tool", "mcp__floorzero__message"), ("tool", "Read"), ("tool", "mcp__floorzero__memory"),
            ("tool", "Write"), ("tool", "mcp__acme__search"), ("tool", "Teleport"), ("tool", "mcp__floorzero__ask_ceo"),
            ("question.blocking", "q"), ("approval.open", "a"), ("tool_error", "e"), ("error", "f"), ("tool_done", "d"),
            ("session", "s"), ("limit", "l"), ("turn", "t"), ("something.new", "n"), ("tool_denied", "Bash"), ("turn_error", "u"),
            ("limit_reached", "v"), ("limit_extra", "w"), ("tool", "read"), ("tool", "Read "), ("tool", "R\u00e9ad"),
        ];
        await AppendAsync(db, [.. samples.Select(sample => Event(company, sample.Kind, sample.Summary))]);
        var newestFirst = samples.Reverse().ToList();

        foreach (var group in Enum.GetValues<LogGroup>())
        {
            var expected = newestFirst.Where(sample => LogGroups.Of(sample.Kind, sample.Summary) == group).Select(sample => sample.Summary);

            Assert.Equal(expected, await SummariesAsync(reader, new LogFilter(group)));
        }

        var shown = newestFirst.Where(sample => LogGroups.Of(sample.Kind, sample.Summary) != LogGroup.Details).Select(sample => sample.Summary);
        Assert.Equal(shown, await SummariesAsync(reader, new LogFilter()));
        Assert.Equal(newestFirst.Select(sample => sample.Summary), await SummariesAsync(reader, All));
    }

    [Fact]
    public async Task Other_company_is_invisible()
    {
        var (reader, company, db) = await OpenAsync();
        var other = Guid.NewGuid();
        await AppendAsync(db, Event(company, summary: "mine"), Event(other, summary: "not mine"));
        var theirs = Assert.Single(await new LogReader(db, other).PageAsync(All, null, 100, Ct));

        Assert.Equal(["mine"], await SummariesAsync(reader, All));
        Assert.Null(await reader.EntryAsync(theirs.Id, Ct));
    }

    [Fact]
    public async Task List_holds_no_detail()
    {
        var (reader, company, db) = await OpenAsync();
        var detail = """{"file_path":"a.cs","content":" """ + new string('x', 30_000) + "\"}";
        await AppendAsync(db, Event(company, "tool", "Write", detail), Event(company, summary: new string('y', 30_000)));

        var rows = await reader.PageAsync(All, null, 100, Ct);

        Assert.Equal(2000, rows[0].Event.Summary.Length);
        Assert.Null(rows[0].Event.Detail);
        Assert.Equal(detail[..2000], rows[1].Event.Detail);
        Assert.Equal("Will a.cs schreiben", ActivityText.Of(rows[1].Event.Kind, rows[1].Event.Summary, rows[1].Event.Detail).Text);
    }

    [Theory]
    [InlineData("tool", true)]
    [InlineData("tool_error", true)]
    [InlineData("tool_denied", true)]
    [InlineData("tool_done", false)]
    [InlineData("turn", false)]
    [InlineData("session", false)]
    public async Task Only_a_sentence_that_needs_the_detail_gets_it(string kind, bool loaded)
    {
        var (reader, company, db) = await OpenAsync();
        var detail = new string('x', 30_000);
        await AppendAsync(db, Event(company, kind, "Bash", detail));

        var row = Assert.Single(await reader.PageAsync(All, null, 100, Ct));

        Assert.Equal(loaded ? detail[..ActivityText.DetailRead] : null, row.Event.Detail);
    }

    [Fact]
    public async Task Team_without_people_reads_nothing()
    {
        var (_, company, db) = await OpenAsync();
        await AppendAsync(db, [.. Enumerable.Range(1, 200).Select(_ => Event(company))]);
        var counted = new RowsRead(fixture.ConnectionString);
        var reader = new LogReader(counted.Database, company);

        var read = await counted.ByAsync(async () => Assert.Empty(await reader.PageAsync(All with { People = [] }, null, 100, Ct)), Ct);

        Assert.Equal(0, read);
    }

    [Fact]
    public async Task Page_reads_few_more_rows_than_it_shows()
    {
        const int page = 101;
        const int stored = 30_000;
        var (_, company, db) = await OpenAsync();
        var (often, rarely) = (Guid.NewGuid(), Guid.NewGuid());
        // The plan of the server depends on the size, so the table is not a small one
        await using (var connection = await db.OpenAsync(Ct))
        {
            await connection.ExecuteAsync($"""
                INSERT INTO events (uid, company_id, device_id, person_id, kind, summary, detail, at)
                SELECT UNHEX(REPLACE(UUID(), '-', '')), IF(seq % 4 = 0, @other, @company), @company,
                    IF(seq % 50 = 2, @rarely, @often),
                    IF(seq % 2000 = 7, 'question.blocking', IF(seq % 40 = 1, 'tool_error', IF(seq % 3 = 0, 'tool', 'text'))),
                    IF(seq % 3 = 0, 'Write', 'hello'), REPEAT('z', 1500), UTC_TIMESTAMP(6)
                FROM seq_1_to_{stored}
                """, new { company, other = Guid.NewGuid(), often, rarely });
            await connection.ExecuteAsync("ANALYZE TABLE events");
        }

        var counted = new RowsRead(fixture.ConnectionString);
        var reader = new LogReader(counted.Database, company);
        var newest = await reader.PageAsync(All, null, 1, Ct);
        var middle = newest[0].Id - stored / 2;

        (LogFilter Filter, long? Before)[] pages =
        [
            (All, middle), (new LogFilter(), middle), (new LogFilter(LogGroup.Messages), middle), (new LogFilter(LogGroup.Work), middle),
            (All with { PersonId = often }, middle), (new LogFilter(LogGroup.Messages, often), middle), (All with { PersonId = rarely }, null),
            (All with { People = [often, rarely] }, middle),
            // Few hits: only an index finds them without reading the whole list
            (new LogFilter(LogGroup.Decisions), null), (new LogFilter(LogGroup.Decisions, often), null),
        ];
        var bad = new List<string>();
        foreach (var (filter, before) in pages)
        {
            var shown = 0;
            var read = await counted.ByAsync(async () => shown = (await reader.PageAsync(filter, before, page, Ct)).Count, Ct);

            if (!(shown > 0 && read <= shown * 10)) bad.Add($"{filter} before {before}: {read} rows read for {shown} shown");
        }

        Assert.True(bad.Count == 0, string.Join('\n', bad));
    }

    [Fact]
    public async Task Entry_gives_the_full_text()
    {
        var (reader, company, db) = await OpenAsync();
        var sent = Event(company, summary: new string('y', 30_000), detail: new string('x', 30_000), person: Guid.NewGuid()) with
        {
            OrderId = Guid.NewGuid(),
            SessionId = Guid.NewGuid(),
        };
        await AppendAsync(db, sent);
        var listed = Assert.Single(await reader.PageAsync(All, null, 100, Ct));

        var entry = await reader.EntryAsync(listed.Id, Ct);

        Assert.Equal(new StoredEvent(listed.Id, sent), entry);
    }

    [Fact]
    public async Task Unknown_entry_is_nothing()
    {
        var (reader, _, _) = await OpenAsync();

        Assert.Null(await reader.EntryAsync(long.MaxValue, Ct));
    }
}
