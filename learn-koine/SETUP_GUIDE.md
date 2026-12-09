# Authentication Setup

How sign-in works and how to run it locally. For general setup and checks, see the [project README](README.md); for the API and its settings, see the [backend README](backend/README.md).

## Where the code lives

### Backend (.NET 10 Web API)

**Location**: `backend/LearnGreekAPI/`

- `Controllers/AuthController.cs` - register and login endpoints, rate limited per client address
- `Controllers/VerseScoresController.cs` - saved verse scores for the signed-in user
- `Services/UserService.cs` - users in PostgreSQL through EF Core, password hashing and JWT generation
- `Models/` - request and response DTOs and the EF Core context (`AppDbContext.cs`); `Models/Data/` holds the `User` and `VerseScore` entities
- `Program.cs` - JWT authentication, CORS, rate limiting, `/api/health` and the `--migrate` command

Database credentials and the JWT signing key come from .NET user-secrets locally or environment variables in deployment; see [Configuration](backend/README.md#configuration). `appsettings.json` is ignored for local overrides and must not contain committed credentials.

### Frontend (React + Vite)

- `src/authConfig.js` - `AUTH_ENABLED`, true only when `VITE_AUTH_ENABLED=true` at build time
- `src/AuthContext.jsx` - authentication context: login, register, logout and the stored token
- `src/Login.jsx` and `src/Login.css` - the sign-in / register form
- `src/App.jsx` - home page; shows the "Sign in / Register" button and the form when sign-in is on
- `src/ProtectedRoute.jsx` - route wrapper used by the study routes in `src/index.jsx`
- `src/api/config.js` - API base URL (`VITE_API_BASE_URL`, default `http://localhost:5092/api` in dev and same-origin `/api` in production builds)

## How It Works

1. **Sign-in is off by default (guest mode).** With `VITE_AUTH_ENABLED` unset or not `true`, the app shows no sign-in controls, clears any stored token on load, and never calls the auth or score API. Progress and high scores are kept in browser local storage. Production (<https://www.didakey.net>) runs this way.

2. **With sign-in on** (`VITE_AUTH_ENABLED=true`, as on the staging site <https://didakey.droplet.smdhub.ws>):
   - The home page (`/`) shows a "Sign in / Register" button. It opens the form from `Login.jsx` in place on the home page; there is no separate `/login` route.
   - The backend checks the credentials (registration needs a password of at least 8 characters) and returns a JWT that expires after 24 hours.
   - The token and username are stored in localStorage and sent as a bearer token with API calls.
   - Verse high scores for a signed-in user are saved through `/api/VerseScores`. Vocabulary progress, resume location and verb settings stay in browser local storage.

3. **Routes:** `/`, `/vocabulary`, `/parsing-verse/*`, `/verb`, `/about` and `/alphabet` are open in both modes. `ProtectedRoute` only shows "Loading..." until the auth state has been read from storage, then renders the page; it does not redirect anyone to sign in. Visitors who are not signed in study as guests.

## Running the Application

The backend needs PostgreSQL and the settings in the [backend README](backend/README.md#configuration).

### Terminal 1 - Backend:
```bash
./start-backend.sh
# or
cd backend/LearnGreekAPI
export PATH="$HOME/.dotnet:$PATH"
dotnet run
```

Backend runs on: `http://localhost:5092`

### Terminal 2 - Frontend:

Copy `.env.example` to `.env.local` and set `VITE_AUTH_ENABLED=true`, then:

```bash
npm run dev
```

Frontend runs on: `http://localhost:5173`

## Testing

1. Visit `http://localhost:5173`
2. Click "Sign in / Register"
3. Create a new account
4. Parse a verse in Parsing Practice and check that its best score is kept after reloading
5. Sign out and confirm the study pages still open, now as a guest

## Future Enhancements

Planned work on accounts (password reset, longer-lived sessions, learner profiles, passkeys and more) is tracked in the [master plan](../PLAN.md#a-accounts-and-learner-progress).
