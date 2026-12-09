using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using LearnGreekAPI.Models;
using LearnGreekAPI.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LearnGreekAPI.Tests;

public class UserServiceTests : IDisposable
{
    private const string JwtKey = "test-signing-key-that-is-at-least-32-bytes-long";

    private readonly ServiceProvider _provider;
    private readonly UserService _service;

    public UserServiceTests()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Jwt:Key"] = JwtKey })
            .Build();

        _provider = new ServiceCollection()
            .AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(Guid.NewGuid().ToString()))
            .BuildServiceProvider();

        _service = new UserService(configuration, _provider.GetRequiredService<AppDbContext>());
    }

    public void Dispose() => _provider.Dispose();

    [Fact]
    public async Task CreateUser_stores_a_hash_not_the_password()
    {
        var user = await _service.CreateUser("zach", "correct horse");

        Assert.NotEqual(Guid.Empty, user.Id);
        Assert.NotEqual("correct horse", user.PasswordHash);
        Assert.False(string.IsNullOrWhiteSpace(user.PasswordHash));
    }

    [Fact]
    public async Task GetUserByUsername_ignores_case()
    {
        await _service.CreateUser("Zach", "correct horse");

        Assert.NotNull(await _service.GetUserByUsername("zach"));
        Assert.Null(await _service.GetUserByUsername("someone-else"));
    }

    [Fact]
    public async Task ValidatePassword_accepts_only_the_right_password()
    {
        var user = await _service.CreateUser("zach", "correct horse");

        Assert.True(await _service.ValidatePassword(user, "correct horse"));
        Assert.False(await _service.ValidatePassword(user, "wrong horse"));
    }

    [Fact]
    public async Task GenerateJwtToken_carries_the_user_identity()
    {
        var user = await _service.CreateUser("zach", "correct horse");

        var token = new JwtSecurityTokenHandler().ReadJwtToken(_service.GenerateJwtToken(user));

        Assert.Equal("LearnGreekAPI", token.Issuer);
        Assert.Contains("LearnGreekApp", token.Audiences);
        Assert.Equal(user.Id.ToString(), token.Claims.First(c => c.Type == ClaimTypes.NameIdentifier).Value);
        Assert.Equal("zach", token.Claims.First(c => c.Type == JwtRegisteredClaimNames.Sub).Value);
        Assert.True(token.ValidTo > DateTime.UtcNow.AddHours(23));
    }
}
