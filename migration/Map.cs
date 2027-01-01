using Microsoft.Data.SqlClient;

namespace WebFormsUpgrade.Migration;

public class OldRow(SqlDataReader reader)
{
    public object? this[string column] => reader[column] is DBNull ? null : reader[column];

    public string? Text(string column) => (string?)this[column];
}

// Make gives the new value. Matches says if a stored value is right, for values that differ on every run, such as encrypted text
public record Column(string Name, Func<OldRow, object?> Make, Func<OldRow, object?, bool>? Matches = null);

// Where picks the rows that are not copied, and Describe is the SQL text that names such a row in the report
public record Drop(string Where, string Reason, string Describe);

// an optional link whose row may be gone. The link becomes NULL, and the report lists it
public record Link(string Column, string Table, string Key, string Describe);

public record Map(string OldTable, string NewTable, string OldKey, string NewKey, string Select, Column[] Columns)
{
    public Drop[] Drops { get; init; } = [];
    public Link[] Links { get; init; } = [];
    public string From { get; init; } = $"dbo.{OldTable} t";
    public int RowsPerOldRow { get; init; } = 1;
    public bool HasIdentity { get; init; }

    public string Source
    {
        get
        {
            string links = string.Concat(Links.Select(link => $", CASE WHEN {Exists(link)} THEN t.{link.Column} END AS {link.Column}"));
            // CASE, because NOT (unknown) would leave out a row without listing it
            string where = Drops.Length == 0 ? "" : " WHERE " + string.Join(" AND ", Drops.Select(drop => $"CASE WHEN {drop.Where} THEN 1 ELSE 0 END = 0"));
            return $"SELECT {Select}{links} FROM {From}{where} ORDER BY {OldKey}";
        }
    }

    public static string Exists(Link link) => $"EXISTS (SELECT 1 FROM dbo.{link.Table} x WHERE x.{link.Key} = t.{link.Column})";
}
