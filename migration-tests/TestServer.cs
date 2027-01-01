using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Dapper;
using Microsoft.Data.SqlClient;

namespace WebFormsUpgrade.MigrationTests;

// makes throwaway databases on the server in TEST_SQL, a connection string without a database whose login may create databases
public static partial class TestServer
{
    private const string OldSource =
        "https://raw.githubusercontent.com/feliperomero3/bugnetapp/a09723a61220020cace292e319facd2b9662ed66/src/BugNET_WAP/Providers/DataProviders/SqlDataProvider/";

    // the old scripts are not in this repo, so the test downloads them once and checks that they are the same files
    private static readonly (string Name, string Sha256)[] OldScripts =
    [
        ("BugNet.Schema.SqlDataProvider.sql", "a2f21a6500578fc16688cdbc284e34870899f4e2422270ee3baf48a6bbdb52f2"),
        ("BugNet.Data.SqlDataProvider.sql", "374423ad25c41fe8a563242d1818cbd58308131f8910a544f79b4d149959ce72"),
    ];

    private static readonly string Server = Environment.GetEnvironmentVariable("TEST_SQL") ?? throw new InvalidOperationException("Set TEST_SQL.");

    [GeneratedRegex(@"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase)]
    private static partial Regex BatchEnd { get; }

    public static string Here([CallerFilePath] string file = "") => Path.GetDirectoryName(file)!;

    public static async Task<string> CreateAsync(string name)
    {
        string database = $"wfu_test_{name}_{Guid.NewGuid():N}";
        await using SqlConnection connection = new(Server);
        await connection.OpenAsync();
        await connection.ExecuteAsync($"CREATE DATABASE [{database}]", commandTimeout: 120);
        return new SqlConnectionStringBuilder(Server) { InitialCatalog = database }.ConnectionString;
    }

    public static async Task DropAsync(string connectionString)
    {
        SqlConnection.ClearAllPools();
        await using SqlConnection connection = new(Server);
        await connection.OpenAsync();
        await connection.ExecuteAsync($"DROP DATABASE IF EXISTS [{new SqlConnectionStringBuilder(connectionString).InitialCatalog}]", commandTimeout: 120);
    }

    public static async Task<SqlConnection> OpenAsync(string connectionString)
    {
        SqlConnection connection = new(connectionString);
        await connection.OpenAsync();
        return connection;
    }

    // a database as the old installer leaves it, with the test data of seed/
    public static async Task<string> CreateOldAsync(string name, string seedSql)
    {
        Task<string[]> scripts = Task.WhenAll(OldScripts.Select(script => OldScriptAsync(script.Name, script.Sha256)));
        string database = await CreateAsync(name);
        await using SqlConnection connection = await OpenAsync(database);
        foreach (string script in await scripts)
        {
            foreach (string batch in BatchEnd.Split(script).Where(batch => !string.IsNullOrWhiteSpace(batch)))
                await connection.ExecuteAsync(batch, commandTimeout: 120);
        }
        await connection.ExecuteAsync(seedSql, commandTimeout: 120);
        return database;
    }

    public static async Task<(string Sql, string Facts)> SeedAsync()
    {
        string folder = Directory.CreateTempSubdirectory("wfu-seed-").FullName;
        try
        {
            ProcessStartInfo start = new("node", [Path.Combine(Here(), "../seed/old-database.ts"), folder]) { RedirectStandardError = true };
            using Process node = Process.Start(start)!;
            string errors = await node.StandardError.ReadToEndAsync();
            await node.WaitForExitAsync();
            if (node.ExitCode != 0) throw new InvalidOperationException(errors);
            return (await File.ReadAllTextAsync(Path.Combine(folder, "old-database.sql")), await File.ReadAllTextAsync(Path.Combine(folder, "expected-facts.json")));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    private static readonly SemaphoreSlim Download = new(1);

    private static async Task<string> OldScriptAsync(string name, string sha256)
    {
        string file = Path.Combine(Here(), "old-schema", name);
        await Download.WaitAsync();
        try
        {
            if (!File.Exists(file))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                using HttpClient http = new();
                await File.WriteAllBytesAsync(file, await http.GetByteArrayAsync(OldSource + name));
            }
            byte[] content = await File.ReadAllBytesAsync(file);
            string actual = Convert.ToHexStringLower(SHA256.HashData(content));
            if (actual != sha256) throw new InvalidOperationException($"{name} has the hash {actual}, expected {sha256}. Delete {file} and try again.");
            using StreamReader reader = new(new MemoryStream(content));
            return await reader.ReadToEndAsync();
        }
        finally
        {
            Download.Release();
        }
    }
}
