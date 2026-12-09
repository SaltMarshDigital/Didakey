using System.Text;
using System.Threading.RateLimiting;
using LearnGreekAPI.Content.Api;
using LearnGreekAPI.Content.Seed;
using LearnGreekAPI.Models;
using LearnGreekAPI.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using LearnGreekAPI.Models.Data;
using Microsoft.IdentityModel.Tokens;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container
builder.Services.AddControllers();
builder.Services.AddContentApi(); // public read-only content API under /api/v1 (content-api.md)
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");

// `dotnet LearnGreekAPI.dll --seed-content --source <dir>` seeds the content tables and exits
// (content-schema.md section 6; see backend/README.md). It needs only the connection string.
if (SeedContentCommand.IsRequested(args))
{
    Environment.ExitCode = await SeedContentCommand.RunAsync(args, connectionString, Console.Out, Console.Error);
    return;
}

if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "Database connection is not configured. Set ConnectionStrings:DefaultConnection using .NET user-secrets or the ConnectionStrings__DefaultConnection environment variable.");
}

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(connectionString));

// Add CORS. Origins come from Cors:AllowedOrigins, either as a list or as one
// comma-separated value (handy for the Cors__AllowedOrigins environment variable).
// A site served from the same origin as the API needs no entry here.
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? builder.Configuration["Cors:AllowedOrigins"]?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
    ?? (builder.Environment.IsDevelopment()
        ? ["http://localhost:5173", "http://localhost:3000"]
        : []);

builder.Services.AddCors(options =>
{
    options.AddPolicy(CorsPolicies.AllowFrontend, policy =>
    {
        policy.WithOrigins(allowedOrigins)
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

// Add JWT Authentication
var jwtKey = builder.Configuration["Jwt:Key"];
if (string.IsNullOrWhiteSpace(jwtKey) || Encoding.UTF8.GetByteCount(jwtKey) < 32)
{
    throw new InvalidOperationException(
        "JWT signing key is not configured or is shorter than 32 bytes. Set Jwt:Key using .NET user-secrets or the Jwt__Key environment variable.");
}

var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "LearnGreekAPI";
var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "LearnGreekApp";

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtIssuer,
            ValidAudience = jwtAudience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey))
        };
    });

builder.Services.AddAuthorization();

builder.Services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddScoped<IUserService, UserService>();

// Behind a reverse proxy, take the client address and scheme from its headers.
// Only loopback proxies are trusted by default.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
});

// Slow down password guessing: login and register share a per-address budget.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(RateLimitPolicies.Auth, context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = builder.Configuration.GetValue("RateLimiting:AuthPermitsPerMinute", 10),
                Window = TimeSpan.FromMinutes(1),
            }));
});

var app = builder.Build();

// `dotnet LearnGreekAPI.dll --migrate` applies pending migrations and exits.
// Deploys run this before starting the new version.
if (args.Contains("--migrate"))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
    Console.WriteLine("Migrations applied.");
    return;
}

app.UseForwardedHeaders();
app.UseContentApi();

// Configure the HTTP request pipeline
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors(CorsPolicies.AllowFrontend);
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.MapControllers();
app.MapContentApiFallback();

// Liveness and database check for deploys and uptime monitors.
app.MapGet("/api/health", async (AppDbContext db) =>
    await db.Database.CanConnectAsync()
        ? Results.Ok(new { status = "ok" })
        : Results.Json(new { status = "database unavailable" }, statusCode: StatusCodes.Status503ServiceUnavailable));

app.Run();

public static class RateLimitPolicies
{
    public const string Auth = "auth";
    public const string Content = "content";
}

public static class CorsPolicies
{
    public const string AllowFrontend = "AllowFrontend";
    public const string PublicContent = "PublicContent";
}

// Lets the integration tests start the API with WebApplicationFactory<Program>.
public partial class Program;
