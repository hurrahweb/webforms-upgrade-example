using System.Data;
using Dapper;
using Microsoft.Data.SqlClient;

namespace WebFormsUpgrade.Database;

public class Db(string connectionString)
{
    // without this, Dapper sends a date as the older type datetime, which rounds to 3 milliseconds
    static Db() => SqlMapper.AddTypeMap(typeof(DateTime), DbType.DateTime2);

    public async Task<SqlConnection> OpenAsync(CancellationToken cancel = default)
    {
        SqlConnection connection = new(connectionString);
        try
        {
            await connection.OpenAsync(cancel);
            return connection;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    public async Task<IReadOnlyList<T>> QueryAsync<T>(string sql, object? values = null)
    {
        await using SqlConnection connection = await OpenAsync();
        return (await connection.QueryAsync<T>(sql, values)).AsList();
    }

    public async Task<T?> ValueAsync<T>(string sql, object? values = null)
    {
        await using SqlConnection connection = await OpenAsync();
        return await connection.ExecuteScalarAsync<T>(sql, values);
    }

    // one save is one transaction: all of it is stored, or nothing
    public async Task SaveAsync(Func<SqlConnection, SqlTransaction, Task> save)
    {
        await using SqlConnection connection = await OpenAsync();
        await using SqlTransaction transaction = (SqlTransaction)await connection.BeginTransactionAsync();
        await save(connection, transaction);
        await transaction.CommitAsync();
    }
}
