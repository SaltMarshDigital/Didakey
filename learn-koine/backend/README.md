# LearnGreekAPI Backend

This is the .NET 10 Web API backend for the Learn Greek application. It provides JWT-based authentication for user login and registration.

## Features

- JWT-based authentication
- PostgreSQL storage through Entity Framework Core
- CORS enabled for frontend integration
- Register and Login endpoints

## Prerequisites

- .NET 10 SDK installed (or use the installed version in `~/.dotnet`)

## Running the Backend

1. Navigate to the backend directory:
```bash
cd backend/LearnGreekAPI
```

2. Run the API:
```bash
export PATH="$HOME/.dotnet:$PATH"
dotnet run
```

The API will start on `http://localhost:5092`

## API Endpoints

### POST /api/auth/register
Register a new user.

**Request Body:**
```json
{
  "username": "string",
  "password": "string"
}
```

**Response:**
```json
{
  "token": "jwt-token",
  "username": "string"
}
```

### POST /api/auth/login
Login an existing user.

**Request Body:**
```json
{
  "username": "string",
  "password": "string"
}
```

**Response:**
```json
{
  "token": "jwt-token",
  "username": "string"
}
```

## Configuration

Keep database credentials and JWT signing keys out of tracked files. For local development, initialize .NET user-secrets once from `backend/LearnGreekAPI`:

```bash
dotnet user-secrets init
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=YOUR_DATABASE;Username=YOUR_USERNAME;Password=YOUR_PASSWORD"
dotnet user-secrets set "Jwt:Key" "REPLACE_WITH_A_RANDOM_SECRET_AT_LEAST_32_BYTES_LONG"
```

ASP.NET Core loads these values automatically in Development. In a production environment, provide settings as environment variables instead:

| Variable | Required | Purpose |
| --- | --- | --- |
| `ConnectionStrings__DefaultConnection` | yes | PostgreSQL connection string |
| `Jwt__Key` | yes | JWT signing key, at least 32 bytes |
| `ASPNETCORE_URLS` | yes | Address to listen on, e.g. `http://127.0.0.1:5092` |
| `Cors__AllowedOrigins` | no | Comma-separated origins allowed to call the API from a browser. Not needed when the site and API share an origin. |
| `RateLimiting__AuthPermitsPerMinute` | no | Login and register attempts allowed per client address per minute (default 10) |

The repository ignores `appsettings.json` for local overrides. Do not commit real credentials in it. The API exits at startup when the database connection string or a sufficiently long JWT key is missing.

## Deploying

- **Migrations:** run `dotnet LearnGreekAPI.dll --migrate` before starting a new version. It applies pending migrations and exits.
- **Health check:** `GET /api/health` returns `200 {"status":"ok"}` when the API can reach the database, `503` otherwise.
- **Reverse proxy:** the API trusts `X-Forwarded-For` and `X-Forwarded-Proto` from a proxy on the same host, so rate limiting sees the real client address.

## Notes

- User and verse-score data are stored in PostgreSQL
- Passwords are hashed with ASP.NET Core's `PasswordHasher` (salted PBKDF2). Older SHA-256 hashes are accepted once at login and upgraded.
- JWT tokens expire after 24 hours
- Usernames are unique ignoring case and surrounding whitespace (and Greek final sigma, so `ΖΑΧΑΡΊΑΣ` matches `Ζαχαρίας`). Registration and login trim the name; the stored `Username` keeps the casing the user typed, and `NormalizedUsername` carries a unique index. A registration that loses a race with another for the same name gets the same `400 Username already exists` as the pre-check. The `AddUniqueNormalizedUsername` migration stops with an error naming the clashing usernames if existing accounts collide; it never deletes rows.
- `dotnet-ef` is a local tool: run `dotnet tool restore` in `learn-koine/`, then `dotnet tool run dotnet-ef ...`. Design-time commands need `ConnectionStrings__DefaultConnection` and `Jwt__Key` set (any values will do for `migrations add`).
