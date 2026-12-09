# LearnGreekAPI Backend

This is the .NET 10 Web API backend for the Learn Greek application. It provides JWT-based authentication for user login and registration, and saves each signed-in user's verse high scores. The frontend only calls it when sign-in is turned on (`VITE_AUTH_ENABLED=true`); see the [authentication setup guide](../SETUP_GUIDE.md).

## Features

- JWT-based authentication
- PostgreSQL storage through Entity Framework Core
- CORS origins from configuration (`Cors:AllowedOrigins`; in Development, `http://localhost:5173` and `http://localhost:3000` when unset)
- Register and Login endpoints, rate limited per client address
- Verse-score endpoints for the signed-in user
- Health check and a `--migrate` command for deploys

## Prerequisites

- .NET 10 SDK installed (or use the installed version in `~/.dotnet`)
- PostgreSQL, with the settings under [Configuration](#configuration)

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

Login and register share a rate limit per client address (10 a minute by default); extra attempts get `429`.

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

### Verse scores

All `/api/VerseScores` endpoints need an `Authorization: Bearer <token>` header and act only on the signed-in user's scores. A score is:

```json
{
  "id": "guid",
  "verseReference": "40001001",
  "score": 150,
  "createdAt": "2026-01-01T00:00:00Z",
  "updatedAt": "2026-01-01T00:00:00Z"
}
```

- `GET /api/VerseScores` - all of the user's scores
- `GET /api/VerseScores/{verseReference}` - one score, or `404` if none
- `POST /api/VerseScores` with `{ "verseReference": "40001001", "score": 150 }` - saves a new score (`201`), or returns the existing one (`200`), raising it only when the new score is higher
- `DELETE /api/VerseScores/{verseReference}` - `204`, or `404` if none

### GET /api/health

Returns `200 {"status":"ok"}` when the API can reach the database, `503` otherwise.

### Content API: `/api/v1`

Public, read-only Greek content (plan item C3; contracts and rules in [`docs/design/content-api.md`](../docs/design/content-api.md)). No sign-in, `GET` only, open to any origin (CORS `*`, no credentials), compressed with Brotli or gzip when asked, and limited per client address (600 a minute, bursts of 120). Responses carry `contentVersion`, a weak `ETag` (send it back in `If-None-Match` for a `304`) and `Cache-Control`; `?v=<current version>` makes a response cacheable for a year. Errors are `application/problem+json` with a stable `type` such as `content-unavailable` (`503`, before the content is seeded), `rate-limited` (`429`, with `Retry-After`) or `not-found`.

- `GET /api/v1/content/version` - content versions per area (`text`, `vocabulary`, `grammar`) and source attribution
- `GET /api/v1/books` - the 27 books with `chapterLastVerses` and `missingVerses`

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
| `RateLimiting__ContentPermitsPerMinute`, `RateLimiting__ContentBurst` | no | Content API requests per client address: sustained per minute (default 600) and burst (default 120) |
| `Content__SnapshotRefreshSeconds` | no | How often the content API re-checks the content version in the database (default 30) |

The repository ignores `appsettings.json` for local overrides. Do not commit real credentials in it. The API exits at startup when the database connection string or a sufficiently long JWT key is missing.

## Deploying

- **Migrations:** run `dotnet LearnGreekAPI.dll --migrate` before starting a new version. It applies pending migrations and exits.
- **Health check:** `GET /api/health` (see [above](#get-apihealth)).
- **Reverse proxy:** the API trusts `X-Forwarded-For` and `X-Forwarded-Proto` from a proxy on the same host, so rate limiting sees the real client address.

How the staging site is deployed is described in [Deploying](../docs/deploy.md).

## Seeding Greek content

The content tables (text, lemmas, parsings, vocabulary, word lists, paradigms; see [content schema](../docs/design/content-schema.md)) are filled once per database by the seed command. It reads `SR-usfm/` and `content-seed/` from the repository root and writes everything in one transaction, so a failure leaves the database as it was. Before committing it runs `ANALYZE` on the content tables, so queries straight after a seed get good plans (bulk-loaded tables otherwise have no planner statistics until autovacuum runs). Migrate first.

```bash
cd backend/LearnGreekAPI
dotnet run -- --migrate
dotnet run -- --seed-content --source ../../..
```

| Option | Effect |
| --- | --- |
| `--source <dir>` | Folder holding `SR-usfm/` and `content-seed/` (the repository root, or a copy of both folders). Required. |
| `--report <file>` | Also write the full seed report, with every word that needed a fallback, to a file. The summary always goes to stdout. |
| `--dry-run` | Build and check everything and print the report; no database needed. |
| `--reseed` | Replace seeded content when the database already has a content release. Without it a second seed is refused (exit code 3). |
| `--discard-edits` | With `--reseed`: allowed even though editors' changes are recorded in `ContentEdits`; those changes are lost. |

Only the connection string is needed (`ConnectionStrings:DefaultConnection`, from user-secrets or `ConnectionStrings__DefaultConnection`); the JWT key is not. A full seed takes about 5 seconds. Exit codes: 0 done, 2 usage or input error, 3 refused.

## Tests

- `dotnet test LearnGreekAPI.Tests`: unit tests, no database.
- `dotnet test LearnGreekAPI.IntegrationTests`: seeds a real PostgreSQL 16 database. Set `DIDAKEY_TEST_POSTGRES` to a connection string for a role that may create databases (default `Host=localhost;Port=5432;Username=postgres;Password=postgres`), or start one with `docker run -d -p 5432:5432 -e POSTGRES_PASSWORD=postgres postgres:16`. The seeded database `didakey_test_<hash>` is kept and reused while migrations, seed inputs and seed logic are unchanged; drop old ones by hand (`dropdb didakey_test_...`). Temporary `didakey_test_tmp_*` databases are dropped after each test.

## Notes

- User and verse-score data are stored in PostgreSQL
- Passwords are hashed with ASP.NET Core's `PasswordHasher` (salted PBKDF2). Older SHA-256 hashes are accepted once at login and upgraded.
- JWT tokens expire after 24 hours
- Usernames are unique ignoring case and surrounding whitespace (and Greek final sigma, so `ΖΑΧΑΡΊΑΣ` matches `Ζαχαρίας`). Registration and login trim the name; the stored `Username` keeps the casing the user typed, and `NormalizedUsername` carries a unique index. A registration that loses a race with another for the same name gets the same `400 Username already exists` as the pre-check. The `AddUniqueNormalizedUsername` migration stops with an error naming the clashing usernames if existing accounts collide; it never deletes rows.
- `dotnet-ef` is a local tool: run `dotnet tool restore` in `learn-koine/`, then `dotnet tool run dotnet-ef ...`. Design-time commands need `ConnectionStrings__DefaultConnection` and `Jwt__Key` set (any values will do for `migrations add`).
