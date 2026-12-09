using LearnGreekAPI.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace LearnGreekAPI.IntegrationTests;

/// <summary>
/// The PostgreSQL server the tests use: <c>DIDAKEY_TEST_POSTGRES</c>, a connection string for
/// a role that may create databases (default <c>Host=localhost;Port=5432;Username=postgres;Password=postgres</c>).
/// </summary>
public static class TestPostgres
{
    public const string EnvironmentVariable = "DIDAKEY_TEST_POSTGRES";
    public const string DefaultConnection = "Host=localhost;Port=5432;Username=postgres;Password=postgres";

    public static string ServerConnectionString { get; } =
        Environment.GetEnvironmentVariable(EnvironmentVariable) is { Length: > 0 } value ? value : DefaultConnection;

    /// <summary>The connection string for one database on the test server.</summary>
    public static string For(string database)
        => new NpgsqlConnectionStringBuilder(ServerConnectionString) { Database = database, Pooling = false }.ConnectionString;

    /// <summary>An open connection to the server's maintenance database.</summary>
    public static async Task<NpgsqlConnection> OpenServerAsync()
    {
        var conn = new NpgsqlConnection(For("postgres"));
        try
        {
            await conn.OpenAsync();
        }
        catch (Exception ex) when (ex is NpgsqlException or System.Net.Sockets.SocketException or TimeoutException)
        {
            await conn.DisposeAsync();
            throw new InvalidOperationException(
                $"Cannot connect to the test PostgreSQL server ({EnvironmentVariable} or the default '{DefaultConnection}'). "
                + "Start one with: docker run -d -p 5432:5432 -e POSTGRES_PASSWORD=postgres postgres:16", ex);
        }

        return conn;
    }

    public static async Task ExecAsync(NpgsqlConnection conn, string sql)
    {
        await using var cmd = new NpgsqlCommand(sql, conn);
        await cmd.ExecuteNonQueryAsync();
    }

    public static async Task<T> ScalarAsync<T>(NpgsqlConnection conn, string sql)
    {
        await using var cmd = new NpgsqlCommand(sql, conn);
        return (T)(await cmd.ExecuteScalarAsync())!;
    }

    public static async Task MigrateAsync(string connectionString)
    {
        await using var provider = CreateServices(connectionString);
        await provider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
    }

    /// <summary>A service provider with <see cref="AppDbContext"/> on the given database, as the API registers it.</summary>
    public static ServiceProvider CreateServices(string connectionString)
        => new ServiceCollection().AddDbContext<AppDbContext>(o => o.UseNpgsql(connectionString)).BuildServiceProvider();

    public static string Quote(string identifier) => "\"" + identifier.Replace("\"", "\"\"") + "\"";
}

/// <summary>A migrated, empty database created for one test and dropped afterwards.</summary>
public sealed class TemporaryDatabase : IAsyncDisposable
{
    public string Name { get; }
    public string ConnectionString { get; }

    private TemporaryDatabase(string name)
    {
        Name = name;
        ConnectionString = TestPostgres.For(name);
    }

    public static async Task<TemporaryDatabase> CreateAsync(string purpose)
    {
        var db = new TemporaryDatabase($"didakey_test_tmp_{purpose}_{Guid.NewGuid():N}"[..48]);
        await using (var server = await TestPostgres.OpenServerAsync())
        {
            await TestPostgres.ExecAsync(server, $"CREATE DATABASE {TestPostgres.Quote(db.Name)}");
        }

        await TestPostgres.MigrateAsync(db.ConnectionString);
        return db;
    }

    public async Task<NpgsqlConnection> OpenAsync()
    {
        var conn = new NpgsqlConnection(ConnectionString);
        await conn.OpenAsync();
        return conn;
    }

    public async ValueTask DisposeAsync()
    {
        await using var server = await TestPostgres.OpenServerAsync();
        await TestPostgres.ExecAsync(server, $"DROP DATABASE IF EXISTS {TestPostgres.Quote(Name)} WITH (FORCE)");
    }
}
