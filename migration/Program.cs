using WebFormsUpgrade.Domain;
using WebFormsUpgrade.Migration;

const string Usage = """
    Usage: dotnet run --project migration -- migrate|compare --time-zone <zone> --keys <folder> --report <file>

      --time-zone  the time zone of the old server, for example America/New_York
      --keys       the folder for the encryption keys. The new app needs the same folder
      --report     where to write the report. It names users and issues, so keep it private

    The connection strings come from the environment variables OLD_DATABASE and NEW_DATABASE.
    Stop the old app first. The old database is only read.
    """;

string? Option(string name) => Array.IndexOf(args, name) is int i and >= 0 && i + 1 < args.Length ? args[i + 1] : null;

string? old = Environment.GetEnvironmentVariable("OLD_DATABASE");
string? target = Environment.GetEnvironmentVariable("NEW_DATABASE");
if (args is not ["migrate" or "compare", ..] || Option("--time-zone") is not string zone || Option("--keys") is not string keys
    || Option("--report") is not string file || old is null || target is null)
{
    Console.Error.WriteLine(Usage);
    return 2;
}

Migrator migrator = new(old, target, new OldClock(TimeZoneInfo.FindSystemTimeZoneById(zone)), SecretText.FromFolder(keys));
Report report = args[0] == "migrate" ? await migrator.RunAsync() : await migrator.CompareAsync();
await File.WriteAllTextAsync(file, report.ToMarkdown());
Console.WriteLine($"{report.Problems.Count} problems, {report.Differences.Count} differences, {report.Warnings.Count} warnings. Report: {file}");
return report.Problems.Count == 0 && report.Differences.Count == 0 ? 0 : 1;
