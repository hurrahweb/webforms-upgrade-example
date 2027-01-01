using System.Reflection;
using Dapper;
using Microsoft.Data.SqlClient;

namespace WebFormsUpgrade.Database;

public static class SchemaUpdater
{
    private const string Folder = "WebFormsUpgrade.Database.Scripts.";

    public static IReadOnlyList<string> Scripts { get; } =
        [.. typeof(SchemaUpdater).Assembly.GetManifestResourceNames().Where(name => name.StartsWith(Folder, StringComparison.Ordinal))
            .Select(name => name[Folder.Length..]).Order(StringComparer.Ordinal)];

    public static async Task<IReadOnlyList<string>> PendingAsync(SqlConnection connection, SqlTransaction? transaction = null)
    {
        bool hasTable = await connection.ExecuteScalarAsync<int?>("SELECT OBJECT_ID('dbo.SchemaScripts')", transaction: transaction) is not null;
        IEnumerable<string> done = hasTable
            ? await connection.QueryAsync<string>("SELECT Name FROM dbo.SchemaScripts", transaction: transaction)
            : [];
        return [.. Scripts.Except(done)];
    }

    // runs the scripts that the database has not had yet, in order, each in its own transaction
    public static async Task<IReadOnlyList<string>> UpdateAsync(SqlConnection connection)
    {
        IReadOnlyList<string> pending = await PendingAsync(connection);
        foreach (string name in pending)
        {
            await using SqlTransaction transaction = (SqlTransaction)await connection.BeginTransactionAsync();
            await connection.ExecuteAsync("""
                IF OBJECT_ID('dbo.SchemaScripts') IS NULL
                    CREATE TABLE dbo.SchemaScripts (
                        Name varchar(100) NOT NULL CONSTRAINT PK_SchemaScripts PRIMARY KEY,
                        RanAt datetime2(3) NOT NULL CONSTRAINT DF_SchemaScripts_RanAt DEFAULT SYSUTCDATETIME()
                    )
                """, transaction: transaction);
            await connection.ExecuteAsync(Read(name), transaction: transaction, commandTimeout: 0);
            await connection.ExecuteAsync("INSERT dbo.SchemaScripts (Name) VALUES (@name)", new { name }, transaction);
            await transaction.CommitAsync();
        }
        return pending;
    }

    private static string Read(string name)
    {
        using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(Folder + name)!;
        using StreamReader reader = new(stream);
        return reader.ReadToEnd();
    }
}
