using System.Security.Cryptography;
using System.Text;
using LearnGreekAPI.Content.Seed;
using LearnGreekAPI.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace LearnGreekAPI.IntegrationTests;

/// <summary>
/// One database migrated and seeded with the full real content (content-api.md section 11.2),
/// shared by every test in the <see cref="SeededDatabaseCollection"/>. Its name carries a hash of
/// the migrations, the seed inputs and <see cref="ContentSeeder.LogicVersion"/>: if a database of
/// that name already carries the hash (<c>COMMENT ON DATABASE</c>) it is reused, otherwise it is
/// created, migrated and seeded through <see cref="ContentSeeder.SeedAsync(string, string, ContentSeedOptions?, CancellationToken)"/>.
/// An advisory lock lets two local runs share it. Tests must not change it.
/// </summary>
public sealed class SeededDatabaseFixture : IAsyncLifetime
{
    public string DatabaseName { get; private set; } = string.Empty;
    public string ConnectionString { get; private set; } = string.Empty;
    public string SourceRoot { get; } = FindSourceRoot();

    /// <summary>The report of this run's seed; null when the database was reused.</summary>
    public ContentSeedReport? SeedReport { get; private set; }

    public async Task InitializeAsync()
    {
        var hash = await ComputeHashAsync();
        DatabaseName = "didakey_test_" + hash[..12];
        ConnectionString = TestPostgres.For(DatabaseName);

        await using var server = await TestPostgres.OpenServerAsync();
        await using (var lockCmd = new NpgsqlCommand("SELECT pg_advisory_lock(hashtext(@n))", server))
        {
            lockCmd.Parameters.AddWithValue("n", DatabaseName);
            await lockCmd.ExecuteNonQueryAsync();
        }

        try
        {
            string? comment;
            await using (var cmd = new NpgsqlCommand("SELECT shobj_description(oid, 'pg_database') FROM pg_database WHERE datname = @n", server))
            {
                cmd.Parameters.AddWithValue("n", DatabaseName);
                comment = await cmd.ExecuteScalarAsync() as string;
            }

            if (comment == hash)
            {
                return;
            }

            var quoted = TestPostgres.Quote(DatabaseName);
            await TestPostgres.ExecAsync(server, $"DROP DATABASE IF EXISTS {quoted} WITH (FORCE)");
            await TestPostgres.ExecAsync(server, $"CREATE DATABASE {quoted}");
            await TestPostgres.MigrateAsync(ConnectionString);
            SeedReport = await ContentSeeder.SeedAsync(ConnectionString, SourceRoot);
            await TestPostgres.ExecAsync(server, $"COMMENT ON DATABASE {quoted} IS '{hash}'");
        }
        finally
        {
            await using var unlock = new NpgsqlCommand("SELECT pg_advisory_unlock(hashtext(@n))", server);
            unlock.Parameters.AddWithValue("n", DatabaseName);
            await unlock.ExecuteNonQueryAsync();
        }
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public async Task<NpgsqlConnection> OpenAsync()
    {
        var conn = new NpgsqlConnection(ConnectionString);
        await conn.OpenAsync();
        return conn;
    }

    private async Task<string> ComputeHashAsync()
    {
        await using var services = TestPostgres.CreateServices(TestPostgres.DefaultConnection);
        var migrations = string.Join("\n", services.GetRequiredService<AppDbContext>().Database.GetMigrations());
        var inputs = SeedInputs.Load(SourceRoot).SourceHash;
        var text = $"{migrations}\n{inputs}\nlogic {ContentSeeder.LogicVersion}";
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }

    /// <summary>The repository root: the first folder above the test binaries holding SR-usfm/ and content-seed/.</summary>
    public static string FindSourceRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "SR-usfm")) && Directory.Exists(Path.Combine(dir.FullName, "content-seed")))
            {
                return dir.FullName;
            }
        }

        throw new DirectoryNotFoundException("No folder above the test binaries holds SR-usfm/ and content-seed/.");
    }
}

[CollectionDefinition(Name)]
public sealed class SeededDatabaseCollection : ICollectionFixture<SeededDatabaseFixture>
{
    public const string Name = "Seeded content database";
}
