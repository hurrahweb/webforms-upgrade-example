using System.Text;

namespace WebFormsUpgrade.Migration;

public record TableCount(string OldTable, string NewTable, long OldRows, long NotCopied, long NewRows);

public record DroppedTable(string Table, long Rows, string Reason);

public record RowList(string Title, IReadOnlyList<string> Rows);

public class Report
{
    private const int MaxDifferences = 200;

    public string OldVersion { get; set; } = "";
    public string TimeZone { get; set; } = "";
    public bool Committed { get; set; }
    public List<Problem> Problems { get; } = [];
    public List<string> Warnings { get; } = [];
    public List<TableCount> Tables { get; } = [];
    public List<DroppedTable> DroppedTables { get; } = [];
    public List<RowList> Lists { get; } = [];
    public List<string> Notes { get; } = [];
    public List<string> Differences { get; } = [];

    public void AddDifference(string text)
    {
        if (Differences.Count < MaxDifferences) Differences.Add(text);
    }

    public string ToMarkdown()
    {
        StringBuilder text = new();
        text.AppendLine("# Migration report").AppendLine();
        text.AppendLine(Problems.Count > 0 ? "**Stopped. Nothing was copied.** Solve the problems below and run it again."
            : Differences.Count > 0 ? "**Failed. The new data does not match the old data.**"
            : Committed ? "**Done.** Every row count and every value was compared, and all of them match."
            : "**The databases match.** Every row count and every value was compared.");
        text.AppendLine().AppendLine($"Old version: {(OldVersion == "" ? "not stored" : OldVersion)}. Time zone of the old server: {TimeZone}.");

        foreach (Problem problem in Problems) Section($"Problem: {problem.What}", problem.Rows);
        Section("Differences", Differences);
        Section("Warnings", Warnings);
        if (Tables.Count > 0)
        {
            text.AppendLine().AppendLine("## Row counts").AppendLine();
            text.AppendLine("| Old table | Rows | Not copied | New table | Rows |").AppendLine("|---|---:|---:|---|---:|");
            foreach (TableCount table in Tables) text.AppendLine($"| {table.OldTable} | {table.OldRows} | {table.NotCopied} | {table.NewTable} | {table.NewRows} |");
        }
        if (DroppedTables.Count > 0)
        {
            text.AppendLine().AppendLine("## Tables that are not copied").AppendLine().AppendLine("| Old table | Rows | Reason |").AppendLine("|---|---:|---|");
            foreach (DroppedTable table in DroppedTables) text.AppendLine($"| {table.Table} | {table.Rows} | {table.Reason} |");
        }
        Section("Notes", Notes);
        foreach (RowList list in Lists) Section($"{list.Title} ({list.Rows.Count})", list.Rows);
        return text.ToString();

        void Section(string title, IReadOnlyList<string> rows)
        {
            if (rows.Count == 0) return;
            text.AppendLine().AppendLine($"## {title}").AppendLine();
            foreach (string row in rows) text.AppendLine($"- {row.ReplaceLineEndings(" ")}");
        }
    }
}
