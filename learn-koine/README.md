# Learn Koine Greek

Koine (koy-nay) was the dominant language of the first century in the mediterranian, and is the language of the New Testament. Practice-Koine is built to help
students become better translators by practicing parsing verses and identifying parts of speech.

## Tech Stack

- **Frontend**: React with Vite, React Router, Redux Toolkit
- **Backend**: .NET 10 Web API with JWT authentication and PostgreSQL (EF Core)
- **Hosting**: production at <https://www.didakey.net> on Netlify (frontend only, guest mode); staging at <https://didakey.droplet.smdhub.ws> (full stack, sign-in on), deployed on every merge to `master`. See [Deploying](docs/deploy.md). Since plan item C4, Parsing Practice needs the content API, so this frontend must not be deployed to production while production has no API.

## Getting Started

### Prerequisites

- Node.js 24 (see `.nvmrc`) and npm
- .NET 10 SDK

### Running the Application

#### 1. Install Frontend Dependencies

```bash
npm install
```

#### 2. Start the Backend API

Parsing Practice needs the backend: it reads the Greek text and parsings from the content API (`/api/v1`), so the database must be migrated and seeded first (see [Seeding Greek content](backend/README.md#seeding-greek-content)). Sign-in also needs it (see Authentication below). It needs PostgreSQL, a connection string and a JWT key; see [Configuration](backend/README.md#configuration). Open a terminal and run:

```bash
cd backend/LearnGreekAPI
export PATH="$HOME/.dotnet:$PATH"
dotnet run
```

The backend will run on `http://localhost:5092`

#### 3. Start the Frontend

In a separate terminal:

```bash
npm run dev
```

The frontend will run on `http://localhost:5173`

### Environment

Copy `.env.example` to `.env.local` for local settings:
- `VITE_AUTH_ENABLED` - `true` turns on sign-in, registration and saved scores (needs the backend). Off by default.
- `VITE_API_BASE_URL` - API base URL. Defaults to `http://localhost:5092/api` in dev and same-origin `/api` in production builds.
- `VITE_ADSENSE_CLIENT` - Google AdSense publisher ID. Ads load only when it is set.

### Authentication

Authentication is off by default (guest mode): every page is open and progress is kept in browser local storage. With `VITE_AUTH_ENABLED=true`:
- The home page shows a "Sign in / Register" button that opens the sign-in form on the home page (there is no `/login` route)
- Study pages stay open to visitors who have not signed in; they study as guests
- User accounts and a signed-in user's verse high scores are stored in PostgreSQL

See the [authentication setup guide](SETUP_GUIDE.md) for details.

### API Endpoints

- `POST /api/auth/register` - Register a new user
- `POST /api/auth/login` - Login with username and password
- `GET`, `POST /api/VerseScores` and `GET`, `DELETE /api/VerseScores/{verseReference}` - the signed-in user's verse high scores
- `GET /api/health` - health check
- `GET /api/v1/content/version`, `GET /api/v1/books`, `GET /api/v1/verses/{ref}`, `GET /api/v1/verses/random`, `GET /api/v1/grammar/word-lists[/{id}]` - public read-only Greek content (plan item C3). Parsing Practice reads all its content from these (plan item C4); Vocabulary and Verb Practice still use the bundled files in `src/greek_text/` until C5 and C6.

Details are in the [backend README](backend/README.md#api-endpoints).

## Checks

Run these before opening a pull request; CI runs the same ones.

```bash
npm run lint      # ESLint
npm test          # Vitest (frontend unit tests)
npm run build     # production build
dotnet test learn-koine.sln   # backend tests
```

## Project Structure

```
learn-koine/
├── backend/
│   └── LearnGreekAPI/     # .NET Web API backend
│       ├── Controllers/    # API controllers
│       ├── Models/        # Data models
│       ├── Services/      # Business logic
│       └── Program.cs     # App configuration
├── src/
│   ├── AuthContext.jsx    # Authentication context
│   ├── Login.jsx          # Sign-in / register form shown on the home page
│   ├── ProtectedRoute.jsx # Route protection wrapper
│   └── ...                # Other React components
└── ...
```

## Attribution for base Greek Text:
Witness SR
Produced by the Center for New Testament Restoration (CNTR) 11/30/22
Copyright © 2022 by Alan Bunning released under Creative Commons Attribution 4.0 International License (CC BY-SA 4.0)`;

## Attribution for lexicon:
Taken from this GitHub repository
https://github.com/eliranwong/OpenGNT/tree/master/Lexicons
