using LearnGreekAPI.Controllers;
using LearnGreekAPI.Models;
using LearnGreekAPI.Models.Data;
using LearnGreekAPI.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace LearnGreekAPI.Tests;

/// <summary>
/// Plan item F9. The InMemory provider does not enforce unique indexes, so the
/// race is reproduced by an interceptor that makes SaveChanges fail the way
/// Npgsql does when PostgreSQL rejects the insert. The index itself is checked
/// against real PostgreSQL by hand (see the backend README).
/// </summary>
public class UniqueUsernameTests : IDisposable
{
    private const string JwtKey = "test-signing-key-that-is-at-least-32-bytes-long";

    private readonly FailingSaveInterceptor _interceptor = new();
    private readonly ServiceProvider _provider;
    private readonly AppDbContext _context;
    private readonly UserService _service;

    public UniqueUsernameTests()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Jwt:Key"] = JwtKey })
            .Build();

        _provider = new ServiceCollection()
            .AddDbContext<AppDbContext>(o => o
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .AddInterceptors(_interceptor))
            .BuildServiceProvider();

        _context = _provider.GetRequiredService<AppDbContext>();
        _service = new UserService(configuration, _context, new PasswordHasher<User>());
    }

    public void Dispose() => _provider.Dispose();

    [Fact]
    public void Model_has_a_unique_index_on_the_normalized_username()
    {
        var index = _context.Model.FindEntityType(typeof(User))!.GetIndexes()
            .Single(i => i.Properties.Select(p => p.Name).SequenceEqual([nameof(User.NormalizedUsername)]));

        Assert.True(index.IsUnique);
        Assert.Equal(AppDbContext.UsernameUniqueIndex, index.GetDatabaseName());
    }

    [Fact]
    public async Task CreateUser_trims_and_keeps_display_casing()
    {
        var user = await _service.CreateUser("  Zach\t", "correct horse");

        Assert.Equal("Zach", user.Username);
        Assert.Equal("zach", user.NormalizedUsername);
    }

    [Fact]
    public async Task GetUserByUsername_ignores_case_and_surrounding_whitespace()
    {
        await _service.CreateUser("Zach", "correct horse");

        var found = await _service.GetUserByUsername("  ZACH ");

        Assert.NotNull(found);
        Assert.Equal("Zach", found.Username);
    }

    [Theory]
    [InlineData("Ζαχαρίας", "ΖΑΧΑΡΊΑΣ")]
    [InlineData("ΖΑΧΑΡΊΑΣ", "ζαχαρίας")]
    public async Task GetUserByUsername_treats_greek_final_sigma_as_sigma(string stored, string typed)
    {
        await _service.CreateUser(stored, "correct horse");

        Assert.NotNull(await _service.GetUserByUsername(typed));
    }

    [Fact]
    public async Task CreateUser_turns_the_unique_violation_into_DuplicateUsernameException()
    {
        _interceptor.Failure = UniqueViolation(AppDbContext.UsernameUniqueIndex);

        await Assert.ThrowsAsync<DuplicateUsernameException>(() => _service.CreateUser("zach", "correct horse"));

        // The failed entity is not left tracked, so the context stays usable.
        Assert.Empty(_context.ChangeTracker.Entries<User>());
    }

    [Fact]
    public async Task CreateUser_does_not_hide_other_database_errors()
    {
        _interceptor.Failure = UniqueViolation("IX_Some_Other_Index");

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => _service.CreateUser("zach", "correct horse"));
        Assert.IsNotType<DuplicateUsernameException>(ex);
    }

    [Fact]
    public async Task Register_answers_a_lost_race_exactly_like_the_pre_check()
    {
        var controller = new AuthController(_service);

        // Pre-check path: the name is already stored.
        await _service.CreateUser("Zach", "correct horse");
        var preCheck = await controller.Register(new RegisterRequest { Username = "zach", Password = "another horse" });

        // Race path: the pre-check sees nothing, then the insert hits the index.
        var racing = new AuthController(_service);
        _interceptor.Failure = UniqueViolation(AppDbContext.UsernameUniqueIndex);
        var race = await racing.Register(new RegisterRequest { Username = "Maria", Password = "correct horse" });

        var expected = Assert.IsType<BadRequestObjectResult>(preCheck.Result);
        var actual = Assert.IsType<BadRequestObjectResult>(race.Result);
        Assert.Equal("Username already exists", expected.Value);
        Assert.Equal(expected.StatusCode, actual.StatusCode);
        Assert.Equal(expected.Value, actual.Value);
    }

    [Fact]
    public async Task Register_and_login_trim_the_username()
    {
        var controller = new AuthController(_service);

        var registered = await controller.Register(new RegisterRequest { Username = "  Zach ", Password = "correct horse" });
        var login = await controller.Login(new LoginRequest { Username = "ZACH  ", Password = "correct horse" });

        var registeredBody = Assert.IsType<AuthResponse>(Assert.IsType<OkObjectResult>(registered.Result).Value);
        var loginBody = Assert.IsType<AuthResponse>(Assert.IsType<OkObjectResult>(login.Result).Value);
        Assert.Equal("Zach", registeredBody.Username);
        Assert.Equal("Zach", loginBody.Username);
    }

    private static DbUpdateException UniqueViolation(string constraintName) =>
        new("An error occurred while saving the entity changes.",
            new PostgresException(
                messageText: $"duplicate key value violates unique constraint \"{constraintName}\"",
                severity: "ERROR",
                invariantSeverity: "ERROR",
                sqlState: PostgresErrorCodes.UniqueViolation,
                tableName: "Users",
                constraintName: constraintName));

    /// <summary>Makes the next SaveChanges throw <see cref="Failure"/>, once.</summary>
    private sealed class FailingSaveInterceptor : SaveChangesInterceptor
    {
        public Exception? Failure { get; set; }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (Failure is { } failure)
            {
                Failure = null;
                throw failure;
            }
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }
}
