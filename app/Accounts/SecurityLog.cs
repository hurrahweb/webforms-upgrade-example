using Dapper;
using Microsoft.Data.SqlClient;

namespace WebFormsUpgrade.Accounts;

// a detail never holds a password, a code or a name that somebody typed
public record SecurityEvent(DateTime CreatedAt, string Event, Guid? UserId, Guid? ActorId, string? Address, string? Detail);

public static class SecurityLog
{
    public static Task AddAsync(SqlConnection connection, SqlTransaction transaction, SecurityEvent row) => connection.ExecuteAsync("""
        INSERT dbo.SecurityLog (CreatedAt, Event, UserId, ActorId, Address, Detail) VALUES (@CreatedAt, @Event, @UserId, @ActorId, @Address, @Detail)
        """, row, transaction);
}
