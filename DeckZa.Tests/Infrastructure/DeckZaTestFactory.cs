using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using DeckZa.Infrastructure.Data;

namespace DeckZa.Tests.Infrastructure;

/// <summary>
/// TASK3-010 (J1/L2): WebApplicationFactory untuk integration test. Menimpa
/// connection string agar migrate + seed jalan pada database uji terpisah
/// (deckza_test_db), bukan pada dev DB bersama. Database uji dibuat dari koneksi
/// master sebelum app start, karena MigrateAsync tidak membuat database-nya.
/// </summary>
public sealed class DeckZaTestFactory : WebApplicationFactory<Program>
{
    public const string TestDatabaseName = "deckza_test_db";
    public const string TestAuditDatabaseName = "deckza_test_audit_db";

    /// <summary>Folder proyek Api (untuk exports/ dan content root).</summary>
    public string ApiProjectPath => FindApiProjectPath();
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(Environments.Development);
        builder.UseSetting("contentRoot", FindApiProjectPath());

        var defaultConnection = ReplaceDatabaseName(ReadDevConnectionString("DefaultConnection"), TestDatabaseName);
        var auditConnection = ReplaceDatabaseName(ReadDevConnectionString("AuditLogConnection"), TestAuditDatabaseName);

        // J1/L2: database uji dibuat dari koneksi master sebelum app start,
        // karena MigrateAsync di Program.cs tidak membuat database-nya.
        EnsureTestDatabases();

        builder.ConfigureAppConfiguration(config =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = defaultConnection,
                ["ConnectionStrings:AuditLogConnection"] = auditConnection,
                ["Seed:Enabled"] = "true",
            });
        });
    }

    /// <summary>Public agar fixture dapat memastikan DB uji ada sebelum factory dipakai.</summary>
    public void EnsureTestDatabases()
    {
        EnsureDatabase(ReplaceDatabaseName(ReadDevConnectionString("DefaultConnection"), TestDatabaseName));
        EnsureDatabase(ReplaceDatabaseName(ReadDevConnectionString("AuditLogConnection"), TestAuditDatabaseName));
    }

    private static void EnsureDatabase(string connectionString)
    {
        var builder = new SqlConnectionStringBuilder(connectionString);
        var databaseName = builder.InitialCatalog;

        using var connection = new SqlConnection(
            new SqlConnectionStringBuilder(connectionString) { InitialCatalog = "master" }.ConnectionString);
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = $"""
            IF DB_ID(N'{databaseName.Replace("'", "''")}') IS NULL
                CREATE DATABASE [{databaseName.Replace("]", "]]")}];
            """;
        command.ExecuteNonQuery();
    }

    private static string ReadDevConnectionString(string name)
    {
        var path = Path.Combine(FindApiProjectPath(), "appsettings.Development.json");
        var config = new ConfigurationBuilder().AddJsonFile(path).Build();
        return config.GetConnectionString(name) ?? string.Empty;
    }

    private static string ReplaceDatabaseName(string connectionString, string databaseName)
        => System.Text.RegularExpressions.Regex.Replace(
            connectionString,
            @"Database=[^;]+",
            $"Database={databaseName}",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    private static string FindApiProjectPath()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && dir.Parent is not null && !File.Exists(Path.Combine(dir.FullName, "DeckZa.Api.csproj")))
        {
            dir = dir.Parent;
        }

        return dir.FullName;
    }
}
