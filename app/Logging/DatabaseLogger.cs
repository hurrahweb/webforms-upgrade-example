using System.Threading.Channels;
using Dapper;
using Microsoft.Data.SqlClient;
using WebFormsUpgrade.Database;

namespace WebFormsUpgrade.Logging;

public record LogRow(DateTime CreatedAt, string Level, string Logger, string Thread, string UserName, string Message, string? Exception);

// keeps rows in memory and lets LogWriter store them, so that logging never slows a request
[ProviderAlias("Database")]
public sealed class DatabaseLoggerProvider : ILoggerProvider
{
    private readonly Channel<LogRow> _rows = Channel.CreateBounded<LogRow>(
        new BoundedChannelOptions(10_000) { FullMode = BoundedChannelFullMode.DropWrite, SingleReader = true });

    public ChannelReader<LogRow> Rows => _rows.Reader;

    public ILogger CreateLogger(string categoryName) => new Logger(categoryName, _rows.Writer);

    public void Dispose() => _rows.Writer.TryComplete();

    private sealed class Logger(string category, ChannelWriter<LogRow> rows) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel level) => level != LogLevel.None;

        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? error, Func<TState, Exception?, string> format) =>
            rows.TryWrite(new LogRow(DateTime.UtcNow, level.ToString(), Cut(category, 255), Environment.CurrentManagedThreadId.ToString(), "",
                format(state, error), error?.ToString()));

        private static string Cut(string text, int length) => text.Length <= length ? text : text[..length];
    }
}

public sealed class LogWriter(DatabaseLoggerProvider provider, Db db) : BackgroundService
{
    private const string InsertSql = """
        INSERT dbo.Log (CreatedAt, Level, Logger, Thread, UserName, Message, Exception)
        VALUES (@CreatedAt, @Level, @Logger, @Thread, @UserName, @Message, @Exception)
        """;

    protected override async Task ExecuteAsync(CancellationToken stopping)
    {
        try
        {
            while (await provider.Rows.WaitToReadAsync(stopping)) await StoreAsync();
        }
        catch (OperationCanceledException)
        {
            await StoreAsync();
        }
    }

    private async Task StoreAsync()
    {
        List<LogRow> rows = [];
        while (rows.Count < 200 && provider.Rows.TryRead(out LogRow? row)) rows.Add(row);
        if (rows.Count == 0) return;
        try
        {
            await using SqlConnection connection = await db.OpenAsync();
            await connection.ExecuteAsync(InsertSql, rows);
        }
        catch (Exception error) when (error is SqlException or InvalidOperationException)
        {
            // a log row about this would come back here, so it goes to the console only
            await Console.Error.WriteLineAsync($"Could not store {rows.Count} log rows: {error.Message}");
        }
    }
}
