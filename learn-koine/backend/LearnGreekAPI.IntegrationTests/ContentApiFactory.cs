using System.Data.Common;
using LearnGreekAPI.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace LearnGreekAPI.IntegrationTests;

/// <summary>
/// The real API (<c>Program</c>) on a test database, in the Production environment. Content endpoints are
/// effectively unlimited and the snapshot is re-checked hourly unless a test overrides a setting
/// (content-api.md 11.2). Every SQL command the app sends is counted in <see cref="Commands"/>.
/// </summary>
public sealed class ContentApiFactory(string connectionString, IReadOnlyDictionary<string, string?>? settings = null)
    : WebApplicationFactory<Program>
{
    public const string JwtKey = "integration-tests-signing-key-not-a-secret-0123456789";
    public const string FrontendOrigin = "http://localhost:5173";

    public CountingCommandInterceptor Commands { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Production");

        var values = new Dictionary<string, string?>
        {
            // The fixtures turn pooling off so databases can be dropped; the API itself pools as in production.
            ["ConnectionStrings:DefaultConnection"] = new NpgsqlConnectionStringBuilder(connectionString) { Pooling = true }.ConnectionString,
            ["Jwt:Key"] = JwtKey,
            ["Cors:AllowedOrigins"] = FrontendOrigin,
            ["RateLimiting:ContentPermitsPerMinute"] = "100000",
            ["RateLimiting:ContentBurst"] = "100000",
            ["Content:SnapshotRefreshSeconds"] = "3600",
        };
        foreach (var (key, value) in settings ?? new Dictionary<string, string?>())
        {
            values[key] = value;
        }

        foreach (var (key, value) in values)
        {
            builder.UseSetting(key, value);
        }

        builder.ConfigureServices(services =>
            services.ConfigureDbContext<AppDbContext>(o => o.AddInterceptors(Commands)));
    }
}

/// <summary>Counts SQL commands, for "no query" and "exactly n queries" assertions (content-api.md 8).</summary>
public sealed class CountingCommandInterceptor : DbCommandInterceptor
{
    private int _count;

    public int Count => Volatile.Read(ref _count);

    public void Reset() => Interlocked.Exchange(ref _count, 0);

    public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
    {
        Interlocked.Increment(ref _count);
        return result;
    }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _count);
        return ValueTask.FromResult(result);
    }

    public override InterceptionResult<object> ScalarExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<object> result)
    {
        Interlocked.Increment(ref _count);
        return result;
    }

    public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<object> result, CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _count);
        return ValueTask.FromResult(result);
    }

    public override InterceptionResult<int> NonQueryExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<int> result)
    {
        Interlocked.Increment(ref _count);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _count);
        return ValueTask.FromResult(result);
    }
}

/// <summary>
/// The seeded database plus one <see cref="ContentApiFactory"/> on it, shared by the content endpoint tests.
/// The seed itself is the same one <see cref="SeededDatabaseFixture"/> gives the seed tests (reused by hash).
/// </summary>
public sealed class ContentApiFixture : IAsyncLifetime
{
    public SeededDatabaseFixture Database { get; } = new();

    public ContentApiFactory Factory { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await Database.InitializeAsync();
        Factory = new ContentApiFactory(Database.ConnectionString);
    }

    public async Task DisposeAsync()
    {
        if (Factory is not null)
        {
            await Factory.DisposeAsync();
        }
    }
}

[CollectionDefinition(Name)]
public sealed class ContentApiCollection : ICollectionFixture<ContentApiFixture>
{
    public const string Name = "Content API on the seeded database";
}
