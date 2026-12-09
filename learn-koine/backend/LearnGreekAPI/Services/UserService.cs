using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using LearnGreekAPI.Models.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Microsoft.IdentityModel.Tokens;
using LearnGreekAPI.Models;

namespace LearnGreekAPI.Services;

public class UserService : IUserService
{
    private readonly IConfiguration _configuration;
    private readonly AppDbContext _context;
    private readonly IPasswordHasher<User> _passwordHasher;

    public UserService(IConfiguration configuration, AppDbContext context, IPasswordHasher<User> passwordHasher)
    {
        _configuration = configuration;
        _context = context;
        _passwordHasher = passwordHasher;
    }

    /// <summary>
    /// The form usernames are compared in: surrounding whitespace removed,
    /// lower-cased, and Greek final sigma (ς) folded to σ so that "ΖΑΧΑΡΊΑΣ"
    /// matches "Ζαχαρίας". Must stay in step with the backfill in the
    /// <c>AddUniqueNormalizedUsername</c> migration.
    /// </summary>
    public static string NormalizeUsername(string username) =>
        username.Trim().ToLowerInvariant().Replace('ς', 'σ');

    public async Task<User?> GetUserByUsername(string username)
    {
        var normalized = NormalizeUsername(username);
        return await _context.Users.FirstOrDefaultAsync(u => u.NormalizedUsername == normalized);
    }

    public async Task<User> CreateUser(string username, string password)
    {
        var displayName = username.Trim();
        var user = new User
        {
            Id = Guid.NewGuid(),
            Username = displayName,
            NormalizedUsername = NormalizeUsername(displayName),
            CreatedAt = DateTime.UtcNow
        };
        user.PasswordHash = _passwordHasher.HashPassword(user, password);
        _context.Users.Add(user);
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (IsDuplicateUsername(ex))
        {
            // Another registration for the same name won the race past the
            // controller's pre-check. Leave the context usable.
            _context.Entry(user).State = EntityState.Detached;
            throw new DuplicateUsernameException(displayName, ex);
        }
        return user;
    }

    private static bool IsDuplicateUsername(DbUpdateException ex) =>
        ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: AppDbContext.UsernameUniqueIndex
        };

    public async Task<bool> ValidatePassword(User user, string password)
    {
        var result = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, password);

        // Accounts created before salted hashing was introduced hold a bare
        // SHA-256 digest. Accept it once and upgrade it in place.
        if (result == PasswordVerificationResult.Failed && MatchesLegacyHash(user.PasswordHash, password))
        {
            result = PasswordVerificationResult.SuccessRehashNeeded;
        }

        if (result == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.PasswordHash = _passwordHasher.HashPassword(user, password);
            await _context.SaveChangesAsync();
        }

        return result != PasswordVerificationResult.Failed;
    }

    public string GenerateJwtToken(User user)
    {
        var jwtKey = _configuration["Jwt:Key"]
            ?? throw new InvalidOperationException("JWT signing key is not configured.");
        var jwtIssuer = _configuration["Jwt:Issuer"] ?? "LearnGreekAPI";
        var jwtAudience = _configuration["Jwt:Audience"] ?? "LearnGreekApp";

        var securityKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey));
        var credentials = new SigningCredentials(securityKey, SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Username),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.Username)
        };

        var token = new JwtSecurityToken(
            issuer: jwtIssuer,
            audience: jwtAudience,
            claims: claims,
            expires: DateTime.UtcNow.AddHours(24),
            signingCredentials: credentials
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static bool MatchesLegacyHash(string storedHash, string password)
    {
        var legacyHash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(password)));
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(storedHash),
            Encoding.UTF8.GetBytes(legacyHash));
    }
}
